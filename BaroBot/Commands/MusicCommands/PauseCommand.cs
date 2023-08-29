// -----------------------------------------------------------------------
// <copyright file="PauseCommand.cs" company="Build">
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
    /// Pauses the player.
    /// </summary>
    /// <returns>A task that represents the asynchronous operation.</returns>
    [SlashCommand("pause", description: "Pauses the player.")]
    public async Task PauseAsync()
    {
        LavalinkPlayer? player = await GetPlayerAsync(false);
        if (player is null)
            return;

        if (player.State is PlayerState.Paused)
        {
            await RespondAsync("Player is already paused.");
            return;
        }

        await player.PauseAsync();
        await RespondAsync("Paused.");
    }
}