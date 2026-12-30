// -----------------------------------------------------------------------
// <copyright file="QuoteMessageMap.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Database.Mappings;

using BaroBot.Database.Domain;
using FluentNHibernate.Mapping;

/// <summary>Maps an ID-only index for random quotes.</summary>
public sealed class QuoteMessageMap : ClassMap<QuoteMessage>
{
    /// <summary>Initializes a new instance of the <see cref="QuoteMessageMap"/> class.</summary>
    public QuoteMessageMap()
    {
        Table(nameof(QuoteMessage));
        Id(x => x.MessageId).GeneratedBy.Assigned();
        Map(x => x.GuildId).Not.Nullable().Index("IX_QuoteMessage_Guild_Channel");
        Map(x => x.ChannelId).Not.Nullable().Index("IX_QuoteMessage_Guild_Channel");
    }
}