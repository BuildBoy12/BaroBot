// -----------------------------------------------------------------------
// <copyright file="GuildDepartureMap.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Database.Mappings;

using BaroBot.Database.Domain;
using FluentNHibernate.Mapping;

/// <summary>Maps the durable start of each guild retention period.</summary>
public sealed class GuildDepartureMap : ClassMap<GuildDeparture>
{
    /// <summary>Initializes a new instance of the <see cref="GuildDepartureMap"/> class.</summary>
    public GuildDepartureMap()
    {
        Table(nameof(GuildDeparture));
        Id(row => row.GuildId).GeneratedBy.Assigned();
        Map(row => row.RecordedTicks).Not.Nullable();
    }
}
