// -----------------------------------------------------------------------
// <copyright file="Database.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Database;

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
        string? databasePassword = Environment.GetEnvironmentVariable("DATABASE_PASSWORD");
        if (string.IsNullOrEmpty(databasePassword))
        {
            Log.Error("Environment variable DATABASE_PASSWORD is null");
            return;
        }

        string cs = $"Server=localhost;Port=3306;Database=barobot;Uid=root;Pwd={databasePassword}";
        Log.Debug($"Connecting with string '{cs}'");
        database = DatabaseConfiguration.Build()
            .UsingConnectionString(cs)
            .UsingProvider<MySqlDatabaseProvider>()
            .Create();

        Log.Info("Database opened");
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
}