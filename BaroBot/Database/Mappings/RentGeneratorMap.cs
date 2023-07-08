// -----------------------------------------------------------------------
// <copyright file="RentGeneratorMap.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Database.Mappings;

using BaroBot.Database.Domain;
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
        Id(category => category.Id);
        Map(category => category.ChannelId);
        Map(category => category.GuildId);
        Table(nameof(RentGenerator));
    }
}