// -----------------------------------------------------------------------
// <copyright file="ToggleCommand.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Commands.SteamCommands;

using BaroBot.Database.Domain;
using Discord.Interactions;

public partial class SteamCommand
{
    private const string NotUpdatingResponse = "Roles **will not** be added when new categories are created.";
    private const string UpdatingResponse = "Roles **will** be added when new categories are created.";

    /// <summary>
    /// Toggles whether roles should be automatically added when categories are created.
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation.</returns>
    [SlashCommand("toggle", "Toggles the automatic addition of roles when categories are created")]
    public async Task Toggle()
    {
        SteamLink? existingLink = await _database.FetchOneAsync<SteamLink>(x => x.UserId == Context.User.Id);
        if (existingLink is null)
        {
            await RespondAsync("No steam link found.");
            return;
        }

        existingLink.UpdateAutomatically = !existingLink.UpdateAutomatically;
        await _database.UpdateAsync(existingLink);

        await RespondAsync(existingLink.UpdateAutomatically ? UpdatingResponse : NotUpdatingResponse);
    }
}