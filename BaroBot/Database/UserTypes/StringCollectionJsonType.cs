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
{
    /// <inheritdoc />
    public SqlType[] SqlTypes => [new(DbType.String)];

    /// <inheritdoc />
    public Type ReturnedType => typeof(T);

    /// <inheritdoc />
    public bool IsMutable => true;

    /// <inheritdoc />
    public object? NullSafeGet(DbDataReader rs, string[] names, ISessionImplementor session, object owner)
    {
        var s = NHibernateUtil.String.NullSafeGet(rs, names[0], session, owner) as string;
        if (string.IsNullOrWhiteSpace(s))
            return default(T)!;
        try
        {
            return JsonSerializer.Deserialize<T>(s)!;
        }
        catch
        {
            return Activator.CreateInstance<T>();
        }
    }

    /// <inheritdoc />
    public void NullSafeSet(DbCommand cmd, object? value, int index, ISessionImplementor session)
    {
        var json = value == null ? null : JsonSerializer.Serialize((T)value);
        NHibernateUtil.String.NullSafeSet(cmd, json, index, session);
    }

    /// <inheritdoc />
    public object DeepCopy(object? value) =>
        value == null ? null! : JsonSerializer.Deserialize<T>(JsonSerializer.Serialize((T)value))!;

    /// <inheritdoc />
    public object Replace(object original, object target, object owner) => DeepCopy(original);

    /// <inheritdoc />
    public object Assemble(object cached, object owner) => DeepCopy(cached);

    /// <inheritdoc />
    public object Disassemble(object value) => DeepCopy(value);

    /// <inheritdoc />
    public new bool Equals(object x, object y) => object.Equals(x, y);

    /// <inheritdoc />
    public int GetHashCode(object x) => x?.GetHashCode() ?? 0;
}