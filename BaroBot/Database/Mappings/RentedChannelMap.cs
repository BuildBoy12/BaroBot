// -----------------------------------------------------------------------
// <copyright file="RentedChannelMap.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Database.Mappings;

using BaroBot.Database.Domain;
using FluentNHibernate.Mapping;

/// <summary>
/// Maps the <see cref="RentedChannel"/> class.
/// </summary>
public class RentedChannelMap : ClassMap<RentedChannel>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="RentedChannelMap"/> class.
    /// </summary>
    public RentedChannelMap()
    {
        Id(category => category.Id);
        Map(category => category.ChannelId);
        Map(category => category.GuildId);
        Map(category => category.OwnerId);
        Table(nameof(RentedChannel));
    }
}