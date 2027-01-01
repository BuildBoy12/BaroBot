// -----------------------------------------------------------------------
// <copyright file="UnlinkCommand.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Commands.SteamCommands;

using Discord.Interactions;

public partial class SteamCommand
{
    /// <summary>Removes the invoking member’s Steam data from this guild.</summary>
    /// <returns>A task that responds privately with the result.</returns>
    [SlashCommand("unlink", "Remove your Steam link and saved game list here, keeping current roles")]
    public async Task Unlink()
    {
        await DeferAsync(ephemeral: true);
        await FollowupAsync(await _steamLinkService.UnlinkAsync(Context.Guild.Id, Context.User.Id), ephemeral: true);
    }
}
