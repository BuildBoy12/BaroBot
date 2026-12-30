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
public sealed class RentedChannelMap : ClassMap<RentedChannel>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="RentedChannelMap"/> class.
    /// </summary>
    public RentedChannelMap()
    {
        Table(nameof(RentedChannel));
        Id(rentedChannel => rentedChannel.Id);
        Map(rentedChannel => rentedChannel.ChannelId);
        Map(rentedChannel => rentedChannel.GuildId);
        Map(rentedChannel => rentedChannel.OwnerId);
    }
}