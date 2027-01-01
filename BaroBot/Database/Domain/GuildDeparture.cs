// -----------------------------------------------------------------------
// <copyright file="GuildDeparture.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Database.Domain;

/// <summary>Records a confirmed guild departure independently of the bot’s socket cache.</summary>
public class GuildDeparture
{
    /// <summary>Gets or sets the Discord guild ID used as the primary key.</summary>
    public virtual ulong GuildId { get; set; }

    /// <summary>Gets or sets the time the departure was recorded, in UTC ticks.</summary>
    public virtual long RecordedTicks { get; set; }
}
