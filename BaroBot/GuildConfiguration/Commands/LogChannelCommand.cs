// -----------------------------------------------------------------------
// <copyright file="LogChannelCommand.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.GuildConfiguration.Commands;

using BaroBot.Database.Models;
using Discord.Interactions;
using Discord.WebSocket;

public partial class ConfigureCommand
{
    /// <summary>
    /// Modifies the log channel for the guild.
    /// </summary>
    /// <param name="textChannel">The channel to send chat logs to.</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation.</returns>
    [SlashCommand("log-channel", "Sets the log channel for the server.")]
    public async Task LogChannel(
        [Summary("channel", "The channel to send chat logs to")]
        SocketTextChannel textChannel)
    {
        GuildConfig guildConfig = configCollection.GetOrCreate(Context.Guild);
        guildConfig.LogChannelId = textChannel.Id;
        configCollection.Upsert(guildConfig);
        await RespondAsync($"Set {textChannel.Mention} as the log channel!");
    }
}