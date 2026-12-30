// -----------------------------------------------------------------------
// <copyright file="DatabaseService.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

#pragma warning disable SA1309

namespace BaroBot.Services;

using System.Data;
using System.Linq.Expressions;
using System.Reflection;
using BaroBot.API;
using BaroBot.Database.API;
using BaroBot.Database.Domain;
using Discord.WebSocket;
using FluentNHibernate.Cfg;
using FluentNHibernate.Cfg.Db;
using Microsoft.Extensions.Hosting;
using MySql.Data.MySqlClient;
using NHibernate;
using NHibernate.Linq;
using NHibernate.Tool.hbm2ddl;
using Polly;

/// <summary>
/// Represents the database for persistence.
/// </summary>
public sealed partial class DatabaseService : IHostedService
{
    private readonly DiscordSocketClient _client;
    private readonly EnvironmentConfig _environmentConfig;
    private ISessionFactory? _sessionFactory;

    /// <summary>
    /// Initializes a new instance of the <see cref="DatabaseService"/> class.
    /// </summary>
    /// <param name="client">An instance of the <see cref="DiscordSocketClient"/> class.</param>
    /// <param name="environmentConfig">An instance of the <see cref="EnvironmentConfig"/>.</param>
    public DatabaseService(DiscordSocketClient client, EnvironmentConfig environmentConfig)
    {
        _client = client;
        _environmentConfig = environmentConfig;
    }

    private ISessionFactory Sessions => _sessionFactory
        ?? throw new InvalidOperationException("Database service has not started.");

    /// <inheritdoc />
    public Task StartAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        string connectionString = BuildConnectionString(_environmentConfig);
        _sessionFactory = BuildSession(connectionString);
        Log.Info("Database initialized and schema verified.");
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task StopAsync(CancellationToken cancellationToken)
    {
        _sessionFactory?.Close();
        _sessionFactory?.Dispose();
        _sessionFactory = null;
        return Task.CompletedTask;
    }

    /// <inheritdoc cref="ISession.Delete(object)"/>
    public async Task DeleteAsync<T>(T entity)
        where T : IDatabaseEntity
    {
        await RunTransactionAsync(async session =>
        {
            entity.OnDelete(_client);
            await session.DeleteAsync(entity);
        });
    }

    /// <inheritdoc cref="ISession.Query{T}()"/>
    public async Task<IList<T>> FetchAsync<T>()
        where T : IDatabaseEntity
    {
        using var session = Sessions.OpenSession();
        return await session.Query<T>().ToListAsync();
    }

    /// <summary>
    /// Fetches all entities that match the specified parameters.
    /// </summary>
    /// <param name="predicate">The parameters to search with.</param>
    /// <typeparam name="T">The <see cref="Type"/> of entity to search for.</typeparam>
    /// <returns>The found entities.</returns>
    public async Task<IEnumerable<T>> FetchAsync<T>(Expression<Func<T, bool>> predicate)
        where T : IDatabaseEntity
    {
        using var session = Sessions.OpenSession();
        return await session.Query<T>().Where(predicate).ToListAsync();
    }

    /// <summary>
    /// Fetches the first entity that matches the specified parameters.
    /// </summary>
    /// <param name="predicate">The parameters to search with.</param>
    /// <typeparam name="T">The <see cref="Type"/> of entity to search for.</typeparam>
    /// <returns>The found entity, or null if one is not found.</returns>
    public async Task<T?> FetchOneAsync<T>(Expression<Func<T, bool>> predicate)
        where T : class, IDatabaseEntity
    {
        using var session = Sessions.OpenSession();
        return await session.Query<T>().FirstOrDefaultAsync(predicate);
    }

    /// <inheritdoc cref="ISession.Save(object)"/>
    public async Task SaveAsync<T>(T entity)
        where T : IDatabaseEntity
    {
        await RunTransactionAsync(async session =>
        {
            entity.OnCreate(_client);
            await session.SaveAsync(entity);
        });
    }

    /// <inheritdoc cref="ISession.Update(object)"/>
    public async Task UpdateAsync<T>(T entity)
        where T : IDatabaseEntity
    {
        await RunTransactionAsync(async session => await session.UpdateAsync(entity));
    }

    /// <summary>
    /// Inserts an entity into the database, or updates one if it already exists.
    /// </summary>
    /// <param name="entity">The entity to insert or update.</param>
    /// <typeparam name="T">The <see cref="Type"/> of the entity.</typeparam>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation.</returns>
    public async Task UpsertAsync<T>(T entity)
        where T : IDatabaseEntity
    {
        await RunTransactionAsync(async session =>
        {
            var existing = await session.GetAsync<T>(entity.Id);
            if (existing == null)
                await session.SaveAsync(entity);
            else
                await session.MergeAsync(entity);
        });
    }

    /// <summary>
    /// Parses and validates the configured database port, defaulting to the standard MySQL port if unspecified.
    /// </summary>
    /// <param name="value">The configured database port.</param>
    /// <returns>
    /// The parsed port number, or <c>3306</c> if <paramref name="value"/> is null, empty, or consists entirely of whitespace.
    /// </returns>
    /// <exception cref="InvalidOperationException">
    /// Thrown when the supplied value cannot be parsed as an integer between 1 and 65535, inclusive.
    /// </exception>
    internal static uint ParsePort(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return 3306;

        return uint.TryParse(value, out uint port) && port is > 0 and <= 65535
            ? port
            : throw new InvalidOperationException("BAROBOT_DATABASE_PORT must be between 1 and 65535.");
    }

    private static string BuildConnectionString(EnvironmentConfig config)
    {
        static string Required(string? value, string field) =>
            !string.IsNullOrWhiteSpace(value) ? value : throw new InvalidOperationException($"Missing {field}.");

        return new MySqlConnectionStringBuilder
        {
            Server = string.IsNullOrWhiteSpace(config.DatabaseIp) ? "localhost" : config.DatabaseIp,
            Port = ParsePort(config.DatabasePort),
            Database = Required(config.DatabaseName, "BAROBOT_DATABASE_NAME"),
            UserID = Required(config.DatabaseUser, "BAROBOT_DATABASE_USER"),
            Password = Required(config.DatabasePassword, "BAROBOT_DATABASE_PASSWORD"),
        }.ConnectionString;
    }

    private static ISessionFactory BuildSession(string connectionString)
    {
        var retryPolicy = Policy
            .Handle<Exception>()
            .WaitAndRetry(
                retryCount: 5,
                sleepDurationProvider: _ => TimeSpan.FromSeconds(5),
                onRetry: (exception, timespan, attempt, _) =>
                {
                    Log.Error($"Database startup attempt {attempt} failed ({exception.GetType().Name}). Retrying in {timespan.TotalSeconds}s.");
                });

        return retryPolicy.Execute(() =>
        {
            ISessionFactory sessionFactory = Fluently.Configure()
                .Database(MySQLConfiguration.Standard.Dialect<NHibernate.Dialect.MySQL8Dialect>().Driver<NHibernate.Driver.MySqlDataDriver>().ConnectionString(connectionString))
                .Mappings(configuration => configuration.FluentMappings.AddFromAssembly(Assembly.GetExecutingAssembly()))
                .ExposeConfiguration(configuration =>
                {
                    // Production validates. Only opt into DDL during supervised setup.
                    if (Environment.GetEnvironmentVariable("BAROBOT_SCHEMA_MODE") == "update")
                    {
                        var update = new SchemaUpdate(configuration);
                        update.Execute(false, true);
                        if (update.Exceptions.Any())
                            throw new AggregateException("Schema update failed.", update.Exceptions);
                    }

                    new SchemaValidator(configuration).Validate();
                })
                .BuildSessionFactory();
            return sessionFactory;
        });
    }

    private async Task RunTransactionAsync(Func<ISession, Task> action)
    {
        var factory = Sessions;
        var transactionRetryPolicy = Policy.Handle<NHibernate.Exceptions.GenericADOException>(ex =>
            {
                if (ex.InnerException is MySqlException mysqlEx)
                    return mysqlEx.Number is 1213 or 1205;
                return false;
            })
            .Or<MySqlException>(ex => ex.Number is 1213 or 1205)
            .WaitAndRetryAsync(
                retryCount: 3,
                attempt => TimeSpan.FromSeconds(Math.Pow(2, attempt)),
                (exception, timespan, retryCount, _) =>
                {
                    Log.Warn($"Database transaction retry {retryCount} after {timespan.TotalSeconds}s due to transient error: {exception.Message}");
                });

        await transactionRetryPolicy.ExecuteAsync(async () =>
        {
            using var session = factory.OpenSession();
            using var transaction = session.BeginTransaction(IsolationLevel.ReadCommitted);

            try
            {
                await action(session);
                await transaction.CommitAsync();
            }
            catch (Exception e)
            {
                await transaction.RollbackAsync();
                Log.Error($"Database transaction failed ({e.GetType().Name}).");
                throw;
            }
        });
    }
}