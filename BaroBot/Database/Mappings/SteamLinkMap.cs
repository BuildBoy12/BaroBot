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
public class SteamLinkMap : ClassMap<SteamLink>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="SteamLinkMap"/> class.
    /// </summary>
    public SteamLinkMap()
    {
        Id(steamLink => steamLink.Id);
        Map(steamLink => steamLink.UserId).Not.Nullable();
        Map(steamLink => steamLink.SteamId);
        Map(steamLink => steamLink.KnownGames)
            .CustomType<IntListJsonType>()
            .CustomSqlType("TEXT");

        Map(steamLink => steamLink.LastQueried);
        Map(steamLink => steamLink.UpdateAutomatically);
        Table(nameof(SteamLink));
    }
}