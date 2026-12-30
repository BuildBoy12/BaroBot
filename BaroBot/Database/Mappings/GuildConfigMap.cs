// -----------------------------------------------------------------------
// <copyright file="GuildConfigMap.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Database.Mappings;

using BaroBot.Database.Domain;
using BaroBot.Database.UserTypes;
using FluentNHibernate.Mapping;

/// <summary>
/// Maps the <see cref="GuildConfig"/> class.
/// </summary>
public sealed class GuildConfigMap : ClassMap<GuildConfig>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="GuildConfigMap"/> class.
    /// </summary>
    public GuildConfigMap()
    {
        Table(nameof(GuildConfig));
        Id(guildConfig => guildConfig.Id);
        Map(guildConfig => guildConfig.GuildId).Unique();
        Map(guildConfig => guildConfig.ArchiveCategoryId);
        Map(guildConfig => guildConfig.LogChannelId);
        Map(guildConfig => guildConfig.RentNames).CustomType<StringCollectionJsonType<List<string>>>();
    }
}