// -----------------------------------------------------------------------
// <copyright file="ConfigureCommand.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.GuildConfiguration.Commands;

using BaroBot.Database;
using BaroBot.Database.Models;
using Discord.Interactions;
using Discord.WebSocket;

/// <summary>
/// Contains commands relating to the configuration of a specific guilds preferences.
/// </summary>
[EnabledInDm(false)]
[Group("configure", "Commands related to configuring a guilds preferences")]
public partial class ConfigureCommand : InteractionModuleBase<SocketInteractionContext>
{
    private readonly Database database;

    /// <summary>
    /// Initializes a new instance of the <see cref="ConfigureCommand"/> class.
    /// </summary>
    /// <param name="database">An instance of the <see cref="Database"/> collection.</param>
    public ConfigureCommand(Database database)
    {
        this.database = database;
    }

    private GuildConfig GetOrCreateConfig(SocketGuild guild)
    {
        GuildConfig? guildConfig = database.FetchOne<GuildConfig>(config => config.GuildId == guild.Id);
        if (guildConfig is null)
        {
            guildConfig = new GuildConfig(guild);
            database.Insert(guildConfig);
        }

        return guildConfig;
    }
}