// -----------------------------------------------------------------------
// <copyright file="SkipCommand.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Commands.MusicCommands;

using Lavalink4NET.Players;
using Lavalink4NET.Tracks;

public partial class MusicCommand
{
    /// <summary>
    /// Skips the current track.
    /// </summary>
    /// <returns>A task that represents the asynchronous operation.</returns>
    public async Task Skip()
    {
        LavalinkPlayer? player = await GetPlayerAsync(false);
        if (player is null)
            return;

        if (player.CurrentTrack is null)
        {
            await RespondAsync("Nothing playing!");
            return;
        }

        LavalinkTrack? track = player.CurrentTrack;
        if (track is not null)
        {
            await RespondAsync($"Skipped. Now playing: {track.Uri}");
        }
        else
        {
            await RespondAsync("Skipped. Stopped playing because the queue is now empty.");
        }
    }
}