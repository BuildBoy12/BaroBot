// -----------------------------------------------------------------------
// <copyright file="GuildConfig.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

using BaroBot.Services.API;

namespace BaroBot.Services.Domain;

using Services.API;
using Discord.WebSocket;

/// <summary>
/// Represents a guilds configuration.
/// </summary>
public class GuildConfig : IDatabaseEntity
{
    /// <summary>
    /// Initializes a new instance of the <see cref="GuildConfig"/> class.
    /// </summary>
    public GuildConfig()
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="GuildConfig"/> class.
    /// </summary>
    /// <param name="guild">The guild to take the data from.</param>
    public GuildConfig(SocketGuild guild)
    {
        GuildId = guild.Id;
    }

    /// <inheritdoc />
    public virtual Guid Id { get; set; }

    /// <summary>
    /// Gets or sets the id of the guild.
    /// </summary>
    public virtual ulong GuildId { get; set; }

    /// <summary>
    /// Gets or sets the category that archived channels will be stored at.
    /// </summary>
    public virtual ulong ArchiveCategoryId { get; set; }

    /// <summary>
    /// Gets or sets the id of the channel to log in.
    /// </summary>
    public virtual ulong LogChannelId { get; set; }

    /// <summary>
    /// Gets or sets the default names of channels created by a channel generator.
    /// </summary>
    public virtual List<string> RentNames { get; set; } = new()
    {
        "{0}'s Room",
        "Casa de {0}",
        "{0}'s Safety Closet",
        "{0}'s Special Hell",
        "{0}'s Stash",
        "{0}'s Hidey Hole",
        "Taco",
    };
}