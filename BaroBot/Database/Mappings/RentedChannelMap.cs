// -----------------------------------------------------------------------
// <copyright file="RentedChannelMap.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

using BaroBot.Services.Domain;

namespace BaroBot.Services.Mappings;

using Services.Domain;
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
        Id(rentedChannel => rentedChannel.Id);
        Map(rentedChannel => rentedChannel.ChannelId);
        Map(rentedChannel => rentedChannel.GuildId);
        Map(rentedChannel => rentedChannel.OwnerId);
        Table(nameof(RentedChannel));
    }
}