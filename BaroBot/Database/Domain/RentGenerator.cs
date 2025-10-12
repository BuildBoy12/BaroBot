// -----------------------------------------------------------------------
// <copyright file="RentGenerator.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

using BaroBot.Services.API;

namespace BaroBot.Services.Domain;

using Services.API;
using Discord.Rest;

/// <summary>
/// Represents a discord channel used to generate additional voice channels.
/// </summary>
public class RentGenerator : IDatabaseEntity
{
    /// <summary>
    /// Initializes a new instance of the <see cref="RentGenerator"/> class.
    /// </summary>
    public RentGenerator()
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="RentGenerator"/> class.
    /// </summary>
    /// <param name="restVoiceChannel">The voice channel considered to be a rent generator.</param>
    public RentGenerator(RestVoiceChannel restVoiceChannel)
    {
        ChannelId = restVoiceChannel.Id;
        GuildId = restVoiceChannel.GuildId;
    }

    /// <inheritdoc/>
    public virtual Guid Id { get; set; }

    /// <summary>
    /// Gets or sets the id of the channel.
    /// </summary>
    public virtual ulong ChannelId { get; set; }

    /// <summary>
    /// Gets or sets the id of the guild.
    /// </summary>
    public virtual ulong GuildId { get; set; }
}