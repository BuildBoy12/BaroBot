// -----------------------------------------------------------------------
// <copyright file="RentGenerator.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Models;

using Discord.Rest;

/// <summary>
/// Represents a discord channel used to generate additional voice channels.
/// </summary>
public class RentGenerator : IComparable<RentGenerator>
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

    /// <summary>
    /// Gets or sets the id of the rent generator.
    /// </summary>
    public int Id { get; set; }

    /// <summary>
    /// Gets or sets the id of the channel.
    /// </summary>
    public ulong ChannelId { get; set; }

    /// <summary>
    /// Gets or sets the id of the guild.
    /// </summary>
    public ulong GuildId { get; set; }

    /// <inheritdoc />
    public int CompareTo(RentGenerator? other)
    {
        if (ReferenceEquals(this, other))
            return 0;
        if (ReferenceEquals(null, other))
            return 1;
        return Id.CompareTo(other.Id);
    }
}