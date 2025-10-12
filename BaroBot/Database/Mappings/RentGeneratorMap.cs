// -----------------------------------------------------------------------
// <copyright file="RentGeneratorMap.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

using BaroBot.Services.Domain;

namespace BaroBot.Services.Mappings;

using Services.Domain;
using FluentNHibernate.Mapping;

/// <summary>
/// Maps the <see cref="RentGenerator"/> class.
/// </summary>
public class RentGeneratorMap : ClassMap<RentGenerator>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="RentGeneratorMap"/> class.
    /// </summary>
    public RentGeneratorMap()
    {
        Id(rentGenerator => rentGenerator.Id);
        Map(rentGenerator => rentGenerator.ChannelId);
        Map(rentGenerator => rentGenerator.GuildId);
        Table(nameof(RentGenerator));
    }
}