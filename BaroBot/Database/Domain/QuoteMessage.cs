// -----------------------------------------------------------------------
// <copyright file="QuoteMessage.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Database.Domain;

/// <summary>
/// One indexed Discord message. Discord assigns the primary key, so this type uses
/// the quote-specific database methods instead of the GUID-based entity helpers.
/// </summary>
public class QuoteMessage
{
    /// <summary>Gets or sets the message snowflake.</summary>
    public virtual ulong MessageId { get; set; }

    /// <summary>Gets or sets the server that owns the channel.</summary>
    public virtual ulong GuildId { get; set; }

    /// <summary>Gets or sets the channel that owns the message.</summary>
    public virtual ulong ChannelId { get; set; }
}