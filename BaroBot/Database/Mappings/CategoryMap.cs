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
        DynamicUpdate();
        Id(category => category.Id);
        Version(category => category.Revision).Column("Revision").Not.Nullable();
        Map(category => category.PendingAction).CustomSqlType("TEXT");
        Map(category => category.GuildId).UniqueKey("UX_Category_Guild_Name");
        Map(category => category.Name).Not.Nullable().UniqueKey("UX_Category_Guild_Name");
        Map(category => category.BotOwned).CustomSqlType("TINYINT(1)").Not.Nullable().Default("0");
        Map(category => category.SelfAssignable).CustomSqlType("TINYINT(1)").Not.Nullable().Default("0");
        Map(category => category.CategoryId).Unique();
        Map(category => category.RoleId).Unique();
        Map(category => category.Ip);
        Map(category => category.ResolveIpOnQuery).CustomSqlType("TINYINT(1)");
        Map(category => category.GameId);
    }
}
