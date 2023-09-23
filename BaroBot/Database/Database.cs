// -----------------------------------------------------------------------
// <copyright file="Database.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------
#pragma warning disable SA1309

namespace BaroBot.Database;

using System.Reflection;
using BaroBot.API;
using BaroBot.Database.API;
using FluentNHibernate.Cfg;
using FluentNHibernate.Cfg.Db;
using NHibernate;
using NHibernate.Tool.hbm2ddl;

/// <summary>
/// Represents the database for persistence.
/// </summary>
public class Database
{
    private readonly ISession _session = null!;

    /// <summary>
    /// Initializes a new instance of the <see cref="Database"/> class.
    /// </summary>
    public Database()
    {
        if (!ValidateEnvironmentVariables(
                out string? databaseIp,
                out string? databasePort,
                out string? databaseName,
                out string? databasePassword,
                out string? databaseUser))
        {
            Log.Error("One or more required environment variables were not found. The database will not be opened.");
            return;
        }

        string connectionString = $"Server={databaseIp};Port={databasePort};Database={databaseName};Uid={databaseUser};Pwd={databasePassword};";
        _session = OpenSession(connectionString);
    }

    /// <inheritdoc cref="ISession.Delete(object)"/>
    public void Delete<T>(T entity)
        where T : IDatabaseEntity
    {
        RunTransaction(session => session.Delete(entity));
    }

    /// <inheritdoc cref="ISession.Query{T}()"/>
    public IList<T> Fetch<T>()
        where T : IDatabaseEntity
    {
        try
        {
            return _session.CreateCriteria(typeof(T)).List<T>();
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
        RunTransaction(session => session.Save(entity));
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
        RunTransaction(session => session.SaveOrUpdate(entity));
    }

    private static bool ValidateEnvironmentVariables(
        out string? databaseIp,
        out string? databasePort,
        out string? databaseName,
        out string? databasePassword,
        out string? databaseUser)
    {
        bool validated = true;
        databaseIp = Environment.GetEnvironmentVariable("BAROBOT_DATABASE_IP");
        databasePort = Environment.GetEnvironmentVariable("BAROBOT_DATABASE_PORT");
        databaseName = Environment.GetEnvironmentVariable("BAROBOT_DATABASE_NAME");
        databasePassword = Environment.GetEnvironmentVariable("BAROBOT_DATABASE_PASSWORD");
        databaseUser = Environment.GetEnvironmentVariable("BAROBOT_DATABASE_USER");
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

    private static ISession OpenSession(string connectionString)
    {
        string? setup = Environment.GetEnvironmentVariable("BAROBOT_DATABASE_SETUP");
        ISessionFactory sessionFactory = Fluently.Configure()
            .Database(MySQLConfiguration.Standard.ConnectionString(connectionString))
            .Mappings(configuration => configuration.FluentMappings.AddFromAssembly(Assembly.GetExecutingAssembly()))
            .ExposeConfiguration(configuration =>
            {
                if (!string.Equals("1", setup))
                {
                    new SchemaExport(configuration).Execute(false, true, false);
                    Environment.SetEnvironmentVariable("BAROBOT_DATABASE_SETUP", "1");
                }
            })
            .BuildSessionFactory();

        return sessionFactory.OpenSession();
    }

    private void RunTransaction(Action<ISession> action)
    {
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