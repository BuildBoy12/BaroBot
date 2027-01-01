// -----------------------------------------------------------------------
// <copyright file="SteamLinkMap.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Database.Mappings;

using BaroBot.Database.Domain;
using BaroBot.Database.UserTypes;
using FluentNHibernate.Mapping;

/// <summary>
/// Maps the <see cref="SteamLink"/> class.
/// </summary>
public sealed class SteamLinkMap : ClassMap<SteamLink>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="SteamLinkMap"/> class.
    /// </summary>
    public SteamLinkMap()
    {
        Table(nameof(SteamLink));
        Id(steamLink => steamLink.Id);
        Map(x => x.GuildId).Not.Nullable().Default("0").UniqueKey("UX_SteamLink_Guild_User");
        Map(x => x.UserId).Not.Nullable().UniqueKey("UX_SteamLink_Guild_User");
        Map(steamLink => steamLink.SteamId);
        Map(steamLink => steamLink.KnownGames)
            .CustomType<IntListJsonType>()
            .CustomSqlType("TEXT");

        Map(steamLink => steamLink.LastQueried);
        Map(steamLink => steamLink.UpdateAutomatically).CustomSqlType("TINYINT(1)");
    }
}