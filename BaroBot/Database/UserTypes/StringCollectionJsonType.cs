// -----------------------------------------------------------------------
// <copyright file="StringCollectionJsonType.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Database.UserTypes;

using System.Data;
using System.Data.Common;
using System.Text.Json;
using NHibernate;
using NHibernate.Engine;
using NHibernate.SqlTypes;
using NHibernate.UserTypes;

/// <summary>
/// Defines how collections of type string should be serialized into json.
/// </summary>
/// <typeparam name="T">The type of collection.</typeparam>
public class StringCollectionJsonType<T> : IUserType
    where T : class, IEnumerable<string>, new()
{
    /// <inheritdoc />
    public SqlType[] SqlTypes => [new(DbType.String)];

    /// <inheritdoc />
    public Type ReturnedType => typeof(T);

    /// <inheritdoc />
    public bool IsMutable => true;

    /// <summary>
    /// Reads the mapped JSON column and deserializes its collection.
    /// </summary>
    /// <param name="rs">The current database result reader.</param>
    /// <param name="names">The mapped column names. The first name identifies the JSON column.</param>
    /// <param name="session">The active NHibernate session.</param>
    /// <param name="owner">The entity that owns the mapped collection.</param>
    /// <returns>The deserialized collection, or a new empty collection for missing, null or malformed JSON.</returns>
    public object? NullSafeGet(DbDataReader rs, string[] names, ISessionImplementor session, object owner)
    {
        var s = NHibernateUtil.String.NullSafeGet(rs, names[0], session, owner) as string;
        if (string.IsNullOrWhiteSpace(s))
            return new T();
        try
        {
            return JsonSerializer.Deserialize<T>(s) ?? new T();
        }
        catch (JsonException)
        {
            return new T();
        }
    }

    /// <summary>
    /// Writes the collection to the mapped command parameter as JSON.
    /// </summary>
    /// <param name="cmd">The command being prepared.</param>
    /// <param name="value">The string collection to serialize. A null value is stored as a database null.</param>
    /// <param name="index">The zero-based parameter index.</param>
    /// <param name="session">The active NHibernate session.</param>
    public void NullSafeSet(DbCommand cmd, object? value, int index, ISessionImplementor session)
    {
        var json = value == null ? null : JsonSerializer.Serialize((T)value);
        NHibernateUtil.String.NullSafeSet(cmd, json, index, session);
    }

    /// <summary>
    /// Creates an independent copy for NHibernate change tracking.
    /// </summary>
    /// <param name="value">The value to copy.</param>
    /// <returns>A copy of the collection, or <see langword="null"/> for a null input.</returns>
    public object DeepCopy(object? value) =>
        value == null ? null! : JsonSerializer.Deserialize<T>(JsonSerializer.Serialize((T)value))!;

    /// <summary>
    /// Copies a detached collection for a merge operation.
    /// </summary>
    /// <param name="original">The incoming collection.</param>
    /// <param name="target">The existing destination value.</param>
    /// <param name="owner">The entity that owns the collection.</param>
    /// <returns>An independent copy of the incoming value.</returns>
    public object Replace(object original, object target, object owner) => DeepCopy(original);

    /// <summary>
    /// Reconstructs a collection from its cached representation.
    /// </summary>
    /// <param name="cached">The cached collection.</param>
    /// <param name="owner">The entity that owns the collection.</param>
    /// <returns>An independent copy of the cached value.</returns>
    public object Assemble(object cached, object owner) => DeepCopy(cached);

    /// <summary>
    /// Prepares a copy of the collection for caching.
    /// </summary>
    /// <param name="value">The collection to cache.</param>
    /// <returns>A copy that can be cached independently of the original value.</returns>
    public object Disassemble(object value) => DeepCopy(value);

    /// <summary>
    /// Compares two mapped values for change tracking.
    /// </summary>
    /// <param name="x">The first value.</param>
    /// <param name="y">The second value.</param>
    /// <returns>
    /// <see langword="true"/> for identical references or ordinally equal string sequences in the same order,
    /// otherwise <see langword="false"/>.
    /// </returns>
    public new bool Equals(object x, object y) =>
        ReferenceEquals(x, y) ||
        (x is T left && y is T right && left.SequenceEqual(right, StringComparer.Ordinal));

    /// <summary>
    /// Computes a hash consistent with collection equality.
    /// </summary>
    /// <param name="x">The mapped value to hash.</param>
    /// <returns>An order-sensitive hash of the strings using ordinal comparison, or zero for an incompatible value.</returns>
    public int GetHashCode(object x)
    {
        if (x is not T values)
            return 0;

        var hash = default(HashCode);
        foreach (string value in values)
            hash.Add(value, StringComparer.Ordinal);

        return hash.ToHashCode();
    }
}
