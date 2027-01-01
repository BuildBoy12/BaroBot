// -----------------------------------------------------------------------
// <copyright file="IntListJsonType.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Database.UserTypes;

using System.Data.Common;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using NHibernate;
using NHibernate.Engine;
using NHibernate.SqlTypes;
using NHibernate.UserTypes;

/// <summary>
/// Defines how a list of int should be serialized into json.
/// </summary>
public class IntListJsonType : IUserType
{
    /// <inheritdoc />
    public SqlType[] SqlTypes => [new(System.Data.DbType.String)];

    /// <inheritdoc />
    public Type ReturnedType => typeof(List<int>);

    /// <inheritdoc />
    public bool IsMutable => true;

    /// <summary>Gets or sets the host logger for NHibernate-created instances.</summary>
    internal static ILogger<IntListJsonType> Logger { get; set; } = NullLogger<IntListJsonType>.Instance;

    /// <summary>
    /// Writes the collection to the mapped command parameter as JSON.
    /// </summary>
    /// <param name="cmd">The command being prepared.</param>
    /// <param name="value">The integer list to serialize. A null value is stored as an empty array.</param>
    /// <param name="index">The zero-based parameter index.</param>
    /// <param name="session">The active NHibernate session.</param>
    public void NullSafeSet(DbCommand cmd, object value, int index, ISessionImplementor session)
    {
        var json = JsonSerializer.Serialize(value ?? new List<int>());
        NHibernateUtil.String.NullSafeSet(cmd, json, index, session);
    }

    /// <summary>
    /// Creates an independent copy for NHibernate change tracking.
    /// </summary>
    /// <param name="value">The value to copy.</param>
    /// <returns>A copy of the integer list or an empty list for an incompatible value.</returns>
    public object DeepCopy(object value) =>
        value is List<int> list ? new List<int>(list) : new List<int>();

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
    /// <returns><see langword="true"/> when both JSON representations match, otherwise <see langword="false"/>.</returns>
    public new bool Equals(object x, object y) =>
        JsonSerializer.Serialize(x) == JsonSerializer.Serialize(y);

    /// <summary>
    /// Computes a hash consistent with collection equality.
    /// </summary>
    /// <param name="x">The mapped value to hash.</param>
    /// <returns>The hash of the serialized JSON representation.</returns>
    public int GetHashCode(object x) => JsonSerializer.Serialize(x).GetHashCode();

    /// <summary>
    /// Reads the mapped JSON column and deserializes its collection.
    /// </summary>
    /// <param name="rs">The current database result reader.</param>
    /// <param name="names">The mapped column names. The first name identifies the JSON column.</param>
    /// <param name="session">The active NHibernate session.</param>
    /// <param name="owner">The entity that owns the mapped collection.</param>
    /// <returns>
    /// The integer list, an empty list for missing or malformed input, or <see langword="null"/> for a JSON null
    /// value.
    /// </returns>
    public object? NullSafeGet(DbDataReader rs, string[] names, ISessionImplementor session, object owner)
    {
        var str = NHibernateUtil.String.NullSafeGet(rs, names[0], session, owner) as string;
        if (string.IsNullOrWhiteSpace(str))
            return new List<int>();

        try
        {
            return JsonSerializer.Deserialize<List<int>>(str);
        }
        catch (JsonException ex)
        {
            Logger.LogWarning("Invalid game list JSON ({ErrorType}). Using an empty list.", ex.GetType().Name);
            return new List<int>();
        }
    }
}
