// -----------------------------------------------------------------------
// <copyright file="LogChannelCommand.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.GuildConfiguration.Commands;

using BaroBot.Database.Domain;
using BaroBot.Services;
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
        await DeferAsync(ephemeral: true);
        if (!MessageLoggingService.ValidDestination(textChannel))
        {
            await FollowupAsync("Choose a text channel with an explicit everyone deny. Only the bot and server managers may have view allows. Give the bot send and embed permissions.", ephemeral: true);
            return;
        }

        GuildConfig guildConfig = await GetOrCreateConfig(Context.Guild);
        guildConfig.LogChannelId = textChannel.Id;
        await database.UpsertAsync(guildConfig);
        await FollowupAsync($"Set {textChannel.Mention} as the log channel!", ephemeral: true);
    }
}