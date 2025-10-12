// -----------------------------------------------------------------------
// <copyright file="RentedChannel.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

using BaroBot.Services.API;

namespace BaroBot.Services.Domain;

using Services.API;
using Discord;
using Discord.WebSocket;

/// <summary>
/// Represents a temporary voice channel.
/// </summary>
public class RentedChannel : IDatabaseEntity
{
    /// <summary>
    /// Initializes a new instance of the <see cref="RentedChannel"/> class.
    /// </summary>
    public RentedChannel()
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="RentedChannel"/> class.
    /// </summary>
    /// <param name="channel">The channel that is being rented.</param>
    /// <param name="socketUser">The owner of the rented channel.</param>
    public RentedChannel(IVoiceChannel channel, SocketUser socketUser)
    {
        ChannelId = channel.Id;
        GuildId = channel.GuildId;
        OwnerId = socketUser.Id;
    }

    /// <inheritdoc />
    public virtual Guid Id { get; set; }

    /// <summary>
    /// Gets or sets the id of the discord channel that is being rented.
    /// </summary>
    public virtual ulong ChannelId { get; set; }

    /// <summary>
    /// Gets or sets the id of the guild the rented channel resides in.
    /// </summary>
    public virtual ulong GuildId { get; set; }

    /// <summary>
    /// Gets or sets the id of the user that rented the channel.
    /// </summary>
    public virtual ulong OwnerId { get; set; }
}