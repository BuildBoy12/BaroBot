// -----------------------------------------------------------------------
// <copyright file="GuildConfigurationCollection.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Database.Collections;

using BaroBot.Database.API;
using BaroBot.Database.Models;
using Discord.WebSocket;
using LiteDB;

/// <summary>
/// A <see cref="DatabaseCollection{T}"/> of <see cref="GuildConfig"/>s.
/// </summary>
public class GuildConfigurationCollection : DatabaseCollection<GuildConfig>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="GuildConfigurationCollection"/> class.
    /// </summary>
    /// <param name="database">An instance of the <see cref="LiteDatabase"/> class.</param>
    public GuildConfigurationCollection(LiteDatabase database)
        : base(database)
    {
    }

    /// <summary>
    /// Gets the config for the specified guild, or creates one if it does not exist.
    /// </summary>
    /// <param name="guild">The guild to retrieve the config for.</param>
    /// <returns>The guild's config.</returns>
    public GuildConfig GetOrCreate(SocketGuild guild)
    {
        GuildConfig? config = FindOne(config => config.GuildId == guild.Id);
        if (config is null)
        {
            config = new GuildConfig(guild);
            Collection.Insert(config);
        }

        return config;
    }
}