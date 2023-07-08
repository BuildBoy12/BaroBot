// -----------------------------------------------------------------------
// <copyright file="Database.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Database;

using System.Reflection;
using BaroBot.API;
using BaroBot.Database.API;
using NHibernate;
using NHibernate.Cfg;
using Environment = System.Environment;

/// <summary>
/// Represents the database for persistence.
/// </summary>
public class Database
{
    private readonly ISession session = null!;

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
        Configuration config = new Configuration();
        config.Configure("hibernate.cfg.xml");
        config.AddAssembly(Assembly.GetExecutingAssembly());

        Dictionary<string, string> props = new Dictionary<string, string>
        {
            { "connection.connection_string", connectionString },
        };

        config.AddProperties(props);

        ISessionFactory factory = config.BuildSessionFactory();
        session = factory.OpenSession();
    }

    /// <inheritdoc cref="ISession.Delete(object)"/>
    public void Delete<T>(T entity)
        where T : IDatabaseEntity
        => session.Delete(entity);

    /// <inheritdoc cref="ISession.Query{T}()"/>
    public List<T> Fetch<T>()
        where T : IDatabaseEntity
    {
        try
        {
            return session.Query<T>().ToList();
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
    public void Insert<T>(T entity)
        where T : IDatabaseEntity
        => session.Save(entity);

    /// <inheritdoc cref="ISession.Update(object)"/>
    public void Update<T>(T entity)
        where T : IDatabaseEntity =>
        session.Update(entity);

    /// <summary>
    /// Inserts an entity into the database, or updates one if it already exists.
    /// </summary>
    /// <param name="entity">The entity to insert or update.</param>
    /// <typeparam name="T">The <see cref="Type"/> of the entity.</typeparam>
    public void Upsert<T>(T entity)
        where T : IDatabaseEntity
    {
        try
        {
            if (session.Get<T>(entity.Id) is not null)
                Update(entity);
            else
                Insert(entity);
        }
        catch (Exception)
        {
            Insert(entity);
        }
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
}