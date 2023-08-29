// -----------------------------------------------------------------------
// <copyright file="PositionCommand.cs" company="Build">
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
    /// Shows the track position.
    /// </summary>
    /// <returns>A task that represents the asynchronous operation.</returns>
    [SlashCommand("position", description: "Shows the track position")]
    public async Task Position()
    {
        LavalinkPlayer? player = await GetPlayerAsync(false);
        if (player is null)
            return;

        if (player.CurrentTrack is null)
        {
            await RespondAsync("Nothing playing!");
            return;
        }

        await RespondAsync($"Position: {player.Position?.Position} / {player.CurrentTrack.Duration}.");
    }
}