// -----------------------------------------------------------------------
// <copyright file="SteamLinkMap.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

using BaroBot.Services.Domain;

namespace BaroBot.Services.Mappings;

using Services.Domain;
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
        Map(steamLink => steamLink.UserId);
        Map(steamLink => steamLink.KnownGames);
        Map(steamLink => steamLink.UpdateAutomatically);
        Table(nameof(SteamLink));
    }
}