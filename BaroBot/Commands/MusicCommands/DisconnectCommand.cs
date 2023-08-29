// -----------------------------------------------------------------------
// <copyright file="DisconnectCommand.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Commands.MusicCommands;

using Discord.Interactions;
using Lavalink4NET.Players;

public partial class MusicCommand
{
    /// <summary>
    /// Disconnects from the current voice channel connected to asynchronously.
    /// </summary>
    /// <returns>A task that represents the asynchronous operation.</returns>
    [SlashCommand("disconnect", "Disconnects from the current voice channel connected to")]
    public async Task Disconnect()
    {
        LavalinkPlayer? player = await GetPlayerAsync();
        if (player is null)
            return;

        await player.DisconnectAsync();
        await RespondAsync("Disconnected.");
    }
}