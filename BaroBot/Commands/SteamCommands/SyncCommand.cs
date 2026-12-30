// -----------------------------------------------------------------------
// <copyright file="SyncCommand.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Commands.SteamCommands;

using Discord.Interactions;
using Discord.WebSocket;

public partial class SteamCommand
{
    /// <summary>
    /// Reconciles approved game roles with a usable library.
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation.</returns>
    [SlashCommand("sync", "Add or remove approved game roles using your Steam library in this server")]
    public async Task Sync()
    {
        await DeferAsync(ephemeral: true);
        string result = Context.User is SocketGuildUser member
            ? await _steamLinkService.SyncAsync(member)
            : "Use this command in a server.";
        await FollowupAsync(result, ephemeral: true);
    }
}
