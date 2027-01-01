// -----------------------------------------------------------------------
// <copyright file="DatabaseService.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Services;

using System.Data;
using System.Linq.Expressions;
using System.Reflection;
using BaroBot.Database.API;
using BaroBot.Database.Domain;
using Discord.WebSocket;
using FluentNHibernate.Cfg;
using FluentNHibernate.Cfg.Db;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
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
    private readonly ILogger<DatabaseService> _logger;
    private ISessionFactory? _sessionFactory;

    /// <summary>
    /// Initializes a new instance of the <see cref="DatabaseService"/> class.
    /// </summary>
    /// <param name="client">An instance of the <see cref="DiscordSocketClient"/> class.</param>
    /// <param name="environmentConfig">An instance of the <see cref="EnvironmentConfig"/>.</param>
    /// <param name="logger">The host logger for structured operational events.</param>
    public DatabaseService(DiscordSocketClient client, EnvironmentConfig environmentConfig, ILogger<DatabaseService> logger)
    {
        _logger = logger;
        _client = client;
        _environmentConfig = environmentConfig;
    }

    /// <summary>
    /// Gets the session factory initialized when the database service starts.
    /// </summary>
    /// <exception cref="InvalidOperationException">The service has not started or has already stopped.</exception>
    private ISessionFactory Sessions => _sessionFactory
        ?? throw new InvalidOperationException("Database service has not started.");

    /// <summary>
    /// Initializes the NHibernate session factory and checks the configured schema.
    /// </summary>
    /// <param name="cancellationToken">The token supplied by the host for startup.</param>
    /// <returns>A task that completes when the service has initialized.</returns>
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        string connectionString = BuildConnectionString(_environmentConfig);
        var factory = BuildSession(connectionString);
        try
        {
            await VerifyDatabaseAsync(connectionString, cancellationToken);
            _sessionFactory = factory;
        }
        catch
        {
            factory.Dispose();
            throw;
        }

        _logger.LogInformation("Database initialized and schema verified.");
    }

    /// <summary>
    /// Closes and disposes the active session factory.
    /// </summary>
    /// <param name="cancellationToken">The token supplied by the host for shutdown.</param>
    /// <returns>A task that represents the shutdown operation.</returns>
    public Task StopAsync(CancellationToken cancellationToken)
    {
        _sessionFactory?.Close();
        _sessionFactory?.Dispose();
        _sessionFactory = null;
        return Task.CompletedTask;
    }

    /// <summary>
    /// Invokes the entity’s deletion hook and deletes its row in a transaction.
    /// </summary>
    /// <typeparam name="T">The mapped entity type.</typeparam>
    /// <param name="entity">The persistent entity to delete.</param>
    /// <returns>A task that completes when the deletion commits.</returns>
    public async Task DeleteAsync<T>(T entity)
        where T : IDatabaseEntity
    {
        await RunTransactionAsync(async session =>
        {
            entity.OnDelete(_client);
            await session.DeleteAsync(entity);
        });
    }

    /// <summary>
    /// Loads every row of the specified entity type in a new session.
    /// </summary>
    /// <typeparam name="T">The mapped entity type to query.</typeparam>
    /// <returns>A task that returns all matching entities, including an empty list when the table is empty.</returns>
    public async Task<IList<T>> FetchAsync<T>()
        where T : IDatabaseEntity
    {
        using var session = Sessions.OpenSession();
        return await session.Query<T>().ToListAsync();
    }

    /// <summary>
    /// Loads all entities that match a query predicate.
    /// </summary>
    /// <typeparam name="T">The mapped entity type to query.</typeparam>
    /// <param name="predicate">The filter translated by NHibernate.</param>
    /// <returns>A task that returns the materialized matching entities.</returns>
    public async Task<IEnumerable<T>> FetchAsync<T>(Expression<Func<T, bool>> predicate)
        where T : IDatabaseEntity
    {
        using var session = Sessions.OpenSession();
        return await session.Query<T>().Where(predicate).ToListAsync();
    }

    /// <summary>
    /// Loads the first entity that matches a query predicate.
    /// </summary>
    /// <typeparam name="T">The mapped entity type to query.</typeparam>
    /// <param name="predicate">The filter translated by NHibernate.</param>
    /// <returns>A task that returns the first match, or <see langword="null"/> when no entity matches.</returns>
    public async Task<T?> FetchOneAsync<T>(Expression<Func<T, bool>> predicate)
        where T : class, IDatabaseEntity
    {
        using var session = Sessions.OpenSession();
        return await session.Query<T>().FirstOrDefaultAsync(predicate);
    }

    /// <summary>
    /// Invokes the entity’s creation hook and inserts it in a transaction.
    /// </summary>
    /// <typeparam name="T">The mapped entity type.</typeparam>
    /// <param name="entity">The new entity to persist.</param>
    /// <returns>A task that completes when the insert commits.</returns>
    public async Task SaveAsync<T>(T entity)
        where T : IDatabaseEntity
    {
        await RunTransactionAsync(async session =>
        {
            entity.OnCreate(_client);
            await session.SaveAsync(entity);
        });
    }

    /// <summary>
    /// Persists changes to an existing entity in a transaction.
    /// </summary>
    /// <typeparam name="T">The mapped entity type.</typeparam>
    /// <param name="entity">The entity with the updated values.</param>
    /// <returns>A task that completes when the update commits.</returns>
    public async Task UpdateAsync<T>(T entity)
        where T : IDatabaseEntity
    {
        await RunTransactionAsync(async session => await session.UpdateAsync(entity));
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

    /// <summary>
    /// Validates the MySQL settings and constructs the database connection string.
    /// </summary>
    /// <param name="config">The database settings read from the process environment.</param>
    /// <returns>The connection string used to initialize NHibernate.</returns>
    /// <exception cref="InvalidOperationException">A required setting is missing or the configured port is invalid.</exception>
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

    /// <summary>
    /// Configures the mapped entities and validates the schema. Schema mismatches fail immediately.
    /// </summary>
    /// <param name="connectionString">The MySQL connection string.</param>
    /// <returns>The session factory for the validated database.</returns>
    private ISessionFactory BuildSession(string connectionString)
    {
        var retryPolicy = Policy
            .Handle<Exception>(error => error.GetBaseException() is not SchemaValidationException)
            .WaitAndRetry(
                retryCount: 5,
                sleepDurationProvider: _ => TimeSpan.FromSeconds(5),
                onRetry: (exception, timespan, attempt, _) =>
                {
                    _logger.LogError(
                        LogDiagnostics.Sanitize(exception),
                        "Database startup attempt {Attempt} failed ({ErrorType}). Retrying in {DelaySeconds}s.",
                        attempt,
                        exception.GetType().Name,
                        timespan.TotalSeconds);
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

                    try
                    {
                        new SchemaValidator(configuration).Validate();
                    }
                    catch (SchemaValidationException error)
                    {
                        // NHibernate omits the individual table and column errors from its exception message.
                        string details = string.Join(Environment.NewLine, error.ValidationErrors);
                        throw new InvalidOperationException($"Schema validation failed.{Environment.NewLine}{details}", error);
                    }
                })
                .BuildSessionFactory();
            return sessionFactory;
        });
    }

    /// <summary>
    /// Executes a database operation in a new transaction and retries transient MySQL lock failures.
    /// </summary>
    /// <param name="action">The operation to run with the session for each attempt.</param>
    /// <returns>A task that completes on commit or propagates the final failure after rollback.</returns>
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
                    _logger.LogWarning(
                        LogDiagnostics.Sanitize(exception),
                        "Database transaction retry {RetryCount} after {DelaySeconds}s due to transient error: {ErrorType}",
                        retryCount,
                        timespan.TotalSeconds,
                        exception.GetType().Name);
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
                _logger.LogError(
                    LogDiagnostics.Sanitize(e),
                    "Database transaction failed ({ErrorType}).",
                    e.GetType().Name);
                try
                {
                    if (transaction.IsActive)
                        await transaction.RollbackAsync();
                }
                catch (Exception rollbackError)
                {
                    _logger.LogError(LogDiagnostics.Sanitize(rollbackError), "Rollback also failed.");
                }

                // Preserve the original failure for the transient error policy.
                throw;
            }
        });
    }
}
