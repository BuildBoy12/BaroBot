// -----------------------------------------------------------------------
// <copyright file="ToggleCommand.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Commands.SteamCommands;

using Discord.Interactions;

public partial class SteamCommand
{
    /// <summary>
    /// Toggles this server's automatic game role preference.
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation.</returns>
    [SlashCommand("toggle", "Toggle automatic game roles in this server")]
    public async Task Toggle()
    {
        await DeferAsync(ephemeral: true);
        await FollowupAsync(await _steamLinkService.ToggleAsync(Context.Guild.Id, Context.User.Id), ephemeral: true);
    }
}
