// -----------------------------------------------------------------------
// <copyright file="Database.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Database;

using BaroBot.API;
using BaroBot.Configuration;
using BaroBot.Database.API;
using PetaPoco;
using PetaPoco.Providers;

/// <summary>
/// Represents the database for persistence.
/// </summary>
public class Database
{
    private readonly IDatabase database;

    /// <summary>
    /// Initializes a new instance of the <see cref="Database"/> class.
    /// </summary>
    /// <param name="config">An instance of the <see cref="BotConfig"/> class.</param>
    public Database(BotConfig config)
    {
        string cs = $"server=localhost;userid=dbuser;password={config.DatabasePassword};database=barobot";
        database = DatabaseConfiguration.Build()
            .UsingConnectionString(cs)
            .UsingProvider<MySqlDatabaseProvider>()
            .Create();

        Log.Info("Database opened");
    }

    /// <inheritdoc cref="IDatabase.Delete(object)"/>
    public int Delete<T>(T entity)
        where T : IDatabaseEntity
        => database.Delete(entity);

    /// <inheritdoc cref="IDatabase.Fetch{T}()"/>
    public List<T> Fetch<T>()
        where T : IDatabaseEntity
        => database.Fetch<T>();

    public IEnumerable<T> Fetch<T>(Func<T, bool> func)
        where T : IDatabaseEntity
        => database.Fetch<T>().Where(func);

    public T? FetchOne<T>(Func<T, bool> func)
        where T : IDatabaseEntity
        => database.Fetch<T>().FirstOrDefault(func);

    /// <inheritdoc cref="IDatabase.Insert(object)"/>
    public void Insert<T>(T entity)
        where T : IDatabaseEntity
        => database.Insert(entity);

    /// <inheritdoc cref="IDatabase.Update(object)"/>
    public void Update<T>(T entity)
        where T : IDatabaseEntity =>
        database.Update(entity);

    public void Upsert<T>(T entity)
        where T : IDatabaseEntity
    {
        if (database.Single<T>(entity.Id) is not null)
            Update(entity);
        else
            Insert(entity);
    }
}