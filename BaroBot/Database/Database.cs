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
using BaroBot.Database.Collections;
using LiteDB;

/// <summary>
/// Represents the database for persistence.
/// </summary>
public class Database
{
    private readonly Dictionary<Type, object> collections = new();
    private readonly LiteDatabase database;

    /// <summary>
    /// Initializes a new instance of the <see cref="Database"/> class.
    /// </summary>
    /// <param name="config">An instance of the <see cref="Config"/> class.</param>
    public Database(Config config)
    {
        database = new LiteDatabase(config.DatabaseFile);
        database.Checkpoint();

        RegisterCollections();

        Log.Info("Database opened");
    }

    /// <summary>
    /// Gets the collection of the specified type.
    /// </summary>
    /// <typeparam name="T">The <see cref="Type"/> of the collection.</typeparam>
    /// <returns>The stored collection, or null if it is not registered.</returns>
    public T? GetCollection<T>()
        where T : IDatabaseCollection
    {
        if (collections.TryGetValue(typeof(T), out object? collection))
            return (T)collection;

        return default;
    }

    private void RegisterCollections()
    {
        foreach (Type type in Assembly.GetEntryAssembly()!.GetTypes())
        {
            if (typeof(IDatabaseCollection).IsAssignableFrom(type) && !type.IsAbstract && !type.ContainsGenericParameters)
                collections.Add(type, Activator.CreateInstance(type, database)!);
        }
    }
}