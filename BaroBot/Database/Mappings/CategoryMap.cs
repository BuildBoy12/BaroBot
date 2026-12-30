// -----------------------------------------------------------------------
// <copyright file="CategoryMap.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Database.Mappings;

using BaroBot.Database.Domain;
using FluentNHibernate.Mapping;

/// <summary>
/// Maps the <see cref="Category"/> class.
/// </summary>
public sealed class CategoryMap : ClassMap<Category>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="CategoryMap"/> class.
    /// </summary>
    public CategoryMap()
    {
        Table(nameof(Category));
        Id(category => category.Id);
        Map(category => category.Name).Not.Nullable();
        Map(category => category.BotOwned).Not.Nullable().Default("0");
        Map(category => category.SelfAssignable).Not.Nullable().Default("0");
        Map(category => category.GuildId);
        Map(category => category.CategoryId).Unique();
        Map(category => category.RoleId).Unique();
        Map(category => category.Ip);
        Map(category => category.ResolveIpOnQuery);
        Map(category => category.GameId);
    }
}