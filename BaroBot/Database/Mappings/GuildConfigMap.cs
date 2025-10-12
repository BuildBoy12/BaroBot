// -----------------------------------------------------------------------
// <copyright file="GuildConfigMap.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

using BaroBot.Services.Domain;

namespace BaroBot.Services.Mappings;

using Services.Domain;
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
        Id(guildConfig => guildConfig.Id);
        Map(guildConfig => guildConfig.GuildId);
        Map(guildConfig => guildConfig.ArchiveCategoryId);
        Map(guildConfig => guildConfig.LogChannelId);
        Map(guildConfig => guildConfig.RentNames);
        Table(nameof(GuildConfig));
    }
}