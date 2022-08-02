// -----------------------------------------------------------------------
// <copyright file="DatabaseCollection.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Database.API;

using LiteDB;

/// <summary>
/// A contract for collections that are stored in the database.
/// </summary>
/// <typeparam name="T">The <see cref="Type"/> of item to store.</typeparam>
public abstract class DatabaseCollection<T> : IDatabaseCollection
    where T : IDatabaseEntity
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DatabaseCollection{T}"/> class.
    /// </summary>
    /// <param name="database">The instance of <see cref="LiteDatabase"/> containing the collection.</param>
    protected DatabaseCollection(LiteDatabase database)
    {
        Collection = database.GetCollection<T>();
        Collection.EnsureIndex(entity => entity.Id);
    }

    /// <summary>
    /// Gets the collection of items.
    /// </summary>
    protected ILiteCollection<T> Collection { get; }

    /// <inheritdoc cref="ILiteCollection{T}.Insert(T)"/>
    public BsonValue Add(T item) => Collection.Insert(item);

    /// <inheritdoc cref="ILiteCollection{T}.Delete"/>
    public bool Delete(BsonValue value) => Collection.Delete(value);
}