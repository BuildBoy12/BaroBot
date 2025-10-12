// -----------------------------------------------------------------------
// <copyright file="DatabaseService.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

#pragma warning disable SA1309

namespace BaroBot.Services;

using System.Reflection;
using BaroBot.API;
using BaroBot.Database.API;
using Discord.WebSocket;
using FluentNHibernate.Cfg;
using FluentNHibernate.Cfg.Db;
using Microsoft.Extensions.Hosting;
using NHibernate;
using NHibernate.Tool.hbm2ddl;
using Polly;

/// <summary>
/// Represents the database for persistence.
/// </summary>
public class DatabaseService : IHostedService
{
    private readonly DiscordSocketClient _client;
    private readonly EnvironmentConfig _environmentConfig;
    private ISession? _session;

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
        Log.Warn(connectionString);
        try
        {
            _session = BuildSession(connectionString);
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
        _session?.Close();
        _session?.Dispose();
        return Task.CompletedTask;
    }

    /// <inheritdoc cref="ISession.Delete(object)"/>
    public void Delete<T>(T entity)
        where T : IDatabaseEntity
    {
        RunTransaction(session =>
        {
            entity.OnDelete(_client);
            session.Delete(entity);
        });
    }

    /// <inheritdoc cref="ISession.Query{T}()"/>
    public IList<T> Fetch<T>()
        where T : IDatabaseEntity
    {
        try
        {
            return _session?.CreateCriteria(typeof(T)).List<T>() ?? new List<T>();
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
    /// <param name="func">The parameters to search with.</param>
    /// <typeparam name="T">The <see cref="Type"/> of entity to search for.</typeparam>
    /// <returns>The found entities.</returns>
    public IEnumerable<T> Fetch<T>(Func<T, bool> func)
        where T : IDatabaseEntity
        => Fetch<T>().Where(func);

    /// <summary>
    /// Fetches the first entity that matches the specified parameters.
    /// </summary>
    /// <param name="func">The parameters to search with.</param>
    /// <typeparam name="T">The <see cref="Type"/> of entity to search for.</typeparam>
    /// <returns>The found entity, or null if one is not found.</returns>
    public T? FetchOne<T>(Func<T, bool> func)
        where T : IDatabaseEntity
        => Fetch<T>().FirstOrDefault(func);

    /// <inheritdoc cref="ISession.Save(object)"/>
    public void Save<T>(T entity)
        where T : IDatabaseEntity
    {
        RunTransaction(session =>
        {
            entity.OnCreate(_client);
            session.Save(entity);
        });
    }

    /// <inheritdoc cref="ISession.Update(object)"/>
    public void Update<T>(T entity)
        where T : IDatabaseEntity
    {
        RunTransaction(session => session.Update(entity));
    }

    /// <summary>
    /// Inserts an entity into the database, or updates one if it already exists.
    /// </summary>
    /// <param name="entity">The entity to insert or update.</param>
    /// <typeparam name="T">The <see cref="Type"/> of the entity.</typeparam>
    public void Upsert<T>(T entity)
        where T : IDatabaseEntity
    {
        var matchingEntity = FetchOne<T>(x => x.Id == entity.Id);
        if (matchingEntity == null)
            RunTransaction(session => session.Save(entity));
        else
            RunTransaction(session => session.Update(entity));
    }

    private static ISession BuildSession(string connectionString)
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
            return sessionFactory.OpenSession();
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

    private void RunTransaction(Action<ISession> action)
    {
        if (_session == null)
        {
            Log.Warn("Rejected database transaction, database not initialized.");
            return;
        }

        using ITransaction? transaction = _session.BeginTransaction();
        try
        {
            action(_session);
            transaction.Commit();
        }
        catch (Exception e)
        {
            transaction.Rollback();
            Log.Error($"Error commiting transaction: {e}");
        }
    }
}