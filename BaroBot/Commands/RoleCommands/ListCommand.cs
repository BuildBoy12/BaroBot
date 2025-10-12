// -----------------------------------------------------------------------
// <copyright file="ListCommand.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Commands.RoleCommands;

using Discord;
using Discord.Interactions;

public partial class RoleCommand
{
    /// <summary>
    /// Lists all roles that are available to toggle.
    /// </summary>
    /// <returns>>A <see cref="Task"/> representing the asynchronous operation.</returns>
    [SlashCommand("list", "Lists all available roles")]
    public async Task List()
    {
        if (Context.Guild is null)
        {
            await RespondAsync("This command must be ran in a server.");
            return;
        }

        Embed? availableRoles = await AvailableRoles(Context.User);
        if (availableRoles == null)
        {
            await RespondAsync("There are no toggleable roles available in this server.");
            return;
        }

        await RespondAsync(embed: availableRoles);
    }
}