// -----------------------------------------------------------------------
// <copyright file="ResumeCommand.cs" company="Build">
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
    /// Unpauses the player.
    /// </summary>
    /// <returns>A task that represents the asynchronous operation.</returns>
    [SlashCommand("resume", description: "Resumes the player.", runMode: RunMode.Async)]
    public async Task ResumeAsync()
    {
        LavalinkPlayer? player = await GetPlayerAsync(false);
        if (player is null)
            return;

        if (player.State is not PlayerState.Paused)
        {
            await RespondAsync("Player is not paused.");
            return;
        }

        await player.ResumeAsync();
        await RespondAsync("Resumed.");
    }
}