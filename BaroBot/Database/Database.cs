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
using PetaPoco;
using PetaPoco.Providers;

/// <summary>
/// Represents the database for persistence.
/// </summary>
public class Database
{
    private readonly IDatabase database = null!;

    /// <summary>
    /// Initializes a new instance of the <see cref="Database"/> class.
    /// </summary>
    public Database()
    {
        if (!ValidateEnvironmentVariables(out string? databaseName, out string? databasePassword, out string? databaseUser))
        {
            Log.Error("One or more required environment variables were not found. The database will not be opened.");
            return;
        }

        string connectionString = $"Server=192.168.123.22;Port=3306;Database={databaseName};Uid={databaseUser};Pwd={databasePassword}";
        database = DatabaseConfiguration.Build()
            .UsingConnectionString(connectionString)
            .UsingProvider<MySqlConnectorDatabaseProvider>()
            .UsingDefaultMapper<ConventionMapper>(m =>
            {
                m.InflectTableName = (inflector, s) => inflector.Pluralise(inflector.Underscore(s));
                m.InflectColumnName = (inflector, s) => inflector.Underscore(s);
            })
            .Create();

        Log.Debug("Connecting to database with " + connectionString);
        database.ConnectionOpened += (_, _) => Test();
    }

    private void Test()
    {
        Log.Info("Database opened");
        foreach (var type in Assembly.GetExecutingAssembly().GetTypes())
        {
            if (type.GetCustomAttribute<TableNameAttribute>() is TableNameAttribute tableName)
                database.Execute($"CREATE TABLE IF NOT EXISTS {tableName.Value}");
        }
    }

    /// <inheritdoc cref="IAlterPoco.Delete(object)"/>
    public int Delete<T>(T entity)
        where T : IDatabaseEntity
        => database.Delete(entity);

    /// <inheritdoc cref="IQuery.Fetch{T}()"/>
    public List<T> Fetch<T>()
        where T : IDatabaseEntity
        => database.Fetch<T>();

    /// <summary>
    /// Fetches all entities that match the specified parameters.
    /// </summary>
    /// <param name="func">The parameters to search with.</param>
    /// <typeparam name="T">The <see cref="Type"/> of entity to search for.</typeparam>
    /// <returns>The found entities.</returns>
    public IEnumerable<T> Fetch<T>(Func<T, bool> func)
        where T : IDatabaseEntity
        => database.Fetch<T>().Where(func);

    /// <summary>
    /// Fetches the first entity that matches the specified parameters.
    /// </summary>
    /// <param name="func">The parameters to search with.</param>
    /// <typeparam name="T">The <see cref="Type"/> of entity to search for.</typeparam>
    /// <returns>The found entity, or null if one is not found.</returns>
    public T? FetchOne<T>(Func<T, bool> func)
        where T : IDatabaseEntity
        => database.Fetch<T>().FirstOrDefault(func);

    /// <inheritdoc cref="IAlterPoco.Insert(object)"/>
    public void Insert<T>(T entity)
        where T : IDatabaseEntity
        => database.Insert(entity);

    /// <inheritdoc cref="IAlterPoco.Update(object)"/>
    public void Update<T>(T entity)
        where T : IDatabaseEntity =>
        database.Update(entity);

    /// <summary>
    /// Inserts an entity into the database, or updates one if it already exists.
    /// </summary>
    /// <param name="entity">The entity to insert or update.</param>
    /// <typeparam name="T">The <see cref="Type"/> of the entity.</typeparam>
    public void Upsert<T>(T entity)
        where T : IDatabaseEntity
    {
        if (database.Single<T>(entity.Id) is not null)
            Update(entity);
        else
            Insert(entity);
    }

    private static bool ValidateEnvironmentVariables(out string? databaseName, out string? databasePassword, out string? databaseUser)
    {
        bool validated = true;
        databaseName = Environment.GetEnvironmentVariable("BAROBOT_DATABASE_NAME");
        databasePassword = Environment.GetEnvironmentVariable("BAROBOT_DATABASE_PASSWORD");
        databaseUser = Environment.GetEnvironmentVariable("BAROBOT_DATABASE_USER");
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