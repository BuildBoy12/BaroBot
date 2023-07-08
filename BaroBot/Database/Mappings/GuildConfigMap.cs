// -----------------------------------------------------------------------
// <copyright file="GuildConfigMap.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Database.Mappings;

using BaroBot.Database.Domain;
using FluentNHibernate.Mapping;

/// <summary>
/// Maps the <see cref="GuildConfig"/> class.
/// </summary>
public class GuildConfigMap : ClassMap<GuildConfig>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="GuildConfigMap"/> class.
    /// </summary>
    public GuildConfigMap()
    {
        Id(category => category.Id);
        Map(category => category.GuildId);
        Map(category => category.ArchiveCategoryId);
        Map(category => category.LogChannelId);
        HasMany(category => category.RentNames);
        Table(nameof(GuildConfig));
    }
}