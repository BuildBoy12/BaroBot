// -----------------------------------------------------------------------
// <copyright file="CategoryMap.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

using BaroBot.Services.Domain;

namespace BaroBot.Services.Mappings;

using Services.Domain;
using FluentNHibernate.Mapping;

/// <summary>
/// Maps the <see cref="Category"/> class.
/// </summary>
public class CategoryMap : ClassMap<Category>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="CategoryMap"/> class.
    /// </summary>
    public CategoryMap()
    {
        Id(category => category.Id);
        Map(category => category.Name).Not.Nullable();
        Map(category => category.GuildId);
        Map(category => category.CategoryId);
        Map(category => category.RoleId);
        Map(category => category.Ip);
        Map(category => category.ResolveIpOnQuery);
        Map(category => category.GameId);
        Table(nameof(Category));
    }
}