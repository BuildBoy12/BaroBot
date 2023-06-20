// -----------------------------------------------------------------------
// <copyright file="GuildConfig.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Database.Models;

using BaroBot.Database.API;
using Discord.WebSocket;
using PetaPoco;

/// <summary>
/// Represents a guilds configuration.
/// </summary>
[TableName("ServerConfigs")]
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
    public int Id { get; set; }

    /// <summary>
    /// Gets or sets the id of the guild.
    /// </summary>
    public ulong GuildId { get; set; }

    /// <summary>
    /// Gets or sets the category that archived channels will be stored at.
    /// </summary>
    public ulong ArchiveCategoryId { get; set; }

    /// <summary>
    /// Gets or sets the id of the channel to log in.
    /// </summary>
    public ulong LogChannelId { get; set; }

    /// <summary>
    /// Gets or sets the default names of channels created by a channel generator.
    /// </summary>
    public List<string> RentNames { get; set; } = new()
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