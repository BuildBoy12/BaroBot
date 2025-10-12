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
public class DatabaseService : IHostedService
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

    /// <inheritdoc />
    public Task StartAsync(CancellationToken cancellationToken)
    {
        if (!ValidateEnvironmentConfig(
                _environmentConfig,
                out string? databaseIp,
                out string? databasePort,
                out string? databaseName,
                out string? databasePassword,
                out string? databaseUser))
        {
            Log.Error("One or more required environment variables were not found. The database will not be opened.");
            return Task.CompletedTask;
        }

        string connectionString = $"Server={databaseIp};Port={databasePort};Database={databaseName};Uid={databaseUser};Pwd={databasePassword};";
        try
        {
            _sessionFactory = BuildSession(connectionString);
            Log.Info("Database initialized.");
        }
        catch (Exception e)
        {
            Log.Error($"Database not yet initialized: {e.Message}");
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task StopAsync(CancellationToken cancellationToken)
    {
        _sessionFactory?.Close();
        _sessionFactory?.Dispose();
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
        try
        {
            using var session = _sessionFactory?.OpenSession();
            if (session == null)
                return new List<T>();
            return await session.Query<T>().ToListAsync();
        }
        catch (Exception e)
        {
            Log.Error($"Error while fetching entities of type {typeof(T).Name}: {e}");
            return new List<T>();
        }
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
        try
        {
            using var session = _sessionFactory?.OpenSession();
            if (session == null)
                return new List<T>();
            return await session.Query<T>().Where(predicate).ToListAsync();
        }
        catch (Exception e)
        {
            Log.Error($"Error while fetching entities of type {typeof(T).Name}: {e}");
            return new List<T>();
        }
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
        try
        {
            using var session = _sessionFactory?.OpenSession();
            if (session == null)
                return null;
            return await session.Query<T>().FirstOrDefaultAsync(predicate);
        }
        catch (Exception e)
        {
            Log.Error($"Error while fetching single entity of type {typeof(T).Name}: {e}");
            return null;
        }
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

    private static ISessionFactory BuildSession(string connectionString)
    {
        var retryPolicy = Policy
            .Handle<Exception>()
            .WaitAndRetry(
                retryCount: 5,
                sleepDurationProvider: _ => TimeSpan.FromSeconds(5),
                onRetry: (exception, timespan, attempt, _) =>
                {
                    Log.Error($"Attempt {attempt} failed, retrying in {timespan.TotalSeconds}s...\n{exception}");
                });

        return retryPolicy.Execute(() =>
        {
            ISessionFactory sessionFactory = Fluently.Configure()
                .Database(MySQLConfiguration.Standard.Dialect<NHibernate.Dialect.MySQL8Dialect>().Driver<NHibernate.Driver.MySqlDataDriver>().ConnectionString(connectionString))
                .Mappings(configuration => configuration.FluentMappings.AddFromAssembly(Assembly.GetExecutingAssembly()))
                .ExposeConfiguration(configuration => new SchemaUpdate(configuration).Execute(false, true))
                .BuildSessionFactory();
            return sessionFactory;
        });
    }

    private static bool ValidateEnvironmentConfig(
        EnvironmentConfig environmentConfig,
        out string? databaseIp,
        out string? databasePort,
        out string? databaseName,
        out string? databasePassword,
        out string? databaseUser)
    {
        bool validated = true;

        databaseIp = environmentConfig.DatabaseIp;
        databasePort = environmentConfig.DatabasePort;
        databaseName = environmentConfig.DatabaseName;
        databasePassword = environmentConfig.DatabasePassword;
        databaseUser = environmentConfig.DatabaseUser;

        if (string.IsNullOrEmpty(databaseIp))
        {
            Log.Warn("Environment variable BAROBOT_DATABASE_IP is null, using localhost");
            databaseIp = "localhost";
        }

        if (string.IsNullOrEmpty(databaseIp))
        {
            Log.Warn("Environment variable BAROBOT_DATABASE_PORT is null, using 3306");
            databasePort = "3306";
        }

        if (string.IsNullOrEmpty(databaseName))
        {
            Log.Error("Environment variable BAROBOT_DATABASE_NAME is null");
            validated = false;
        }

        if (string.IsNullOrEmpty(databasePassword))
        {
            Log.Error("Environment variable BAROBOT_DATABASE_PASSWORD is null");
            validated = false;
        }

        if (string.IsNullOrEmpty(databaseUser))
        {
            Log.Error("Environment variable BAROBOT_DATABASE_USER is null");
            validated = false;
        }

        return validated;
    }

    private async Task RunTransactionAsync(Func<ISession, Task> action)
    {
        if (_sessionFactory == null)
        {
            Log.Warn("Rejected database transaction, database not initialized.");
            return;
        }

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
            using var session = _sessionFactory.OpenSession();
            using var transaction = session.BeginTransaction(IsolationLevel.ReadCommitted);

            try
            {
                await action(session);
                await transaction.CommitAsync();
            }
            catch (Exception e)
            {
                await transaction.RollbackAsync();
                Log.Error($"Error committing transaction: {e}");
                throw;
            }
        });
    }
}