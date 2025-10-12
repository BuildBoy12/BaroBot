// -----------------------------------------------------------------------
// <copyright file="IntListJsonType.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Database.UserTypes;

using System.Data.Common;
using System.Text.Json;
using BaroBot.API;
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

    /// <inheritdoc />
    public void NullSafeSet(DbCommand cmd, object value, int index, ISessionImplementor session)
    {
        var json = JsonSerializer.Serialize(value ?? new List<int>());
        NHibernateUtil.String.NullSafeSet(cmd, json, index, session);
    }

    /// <inheritdoc />
    public object DeepCopy(object value) =>
        value is List<int> list ? new List<int>(list) : new List<int>();

    /// <inheritdoc />
    public object Replace(object original, object target, object owner) => DeepCopy(original);

    /// <inheritdoc />
    public object Assemble(object cached, object owner) => DeepCopy(cached);

    /// <inheritdoc />
    public object Disassemble(object value) => DeepCopy(value);

    /// <inheritdoc />
    public new bool Equals(object x, object y) =>
        JsonSerializer.Serialize(x) == JsonSerializer.Serialize(y);

    /// <inheritdoc />
    public int GetHashCode(object x) => JsonSerializer.Serialize(x).GetHashCode();

    /// <inheritdoc />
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
            Log.Warn($"Invalid JSON detected. Returning empty list. Value: '{str}'. {ex}");
            return new List<int>();
        }
    }

}