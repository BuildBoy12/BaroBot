// -----------------------------------------------------------------------
// <copyright file="SteamIdCommand.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Commands.CategoryCommands;

using BaroBot.Database.Domain;
using BaroBot.Services;
using Discord.Interactions;
using Discord.WebSocket;

public partial class CategoryCommand
{
    /// <summary>
    /// Edits a category's steam game id.
    /// </summary>
    /// <param name="socketCategory">The category to edit.</param>
    /// <param name="gameId">The new id.</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation.</returns>
    [SlashCommand("gameid", "Updates a category's steam game id.")]
    public async Task GameId(
        [Summary("category", "The category to edit")]
        SocketCategoryChannel socketCategory,
        [Summary("game-id", "The new id")]
        int gameId)
    {
        await DeferAsync(ephemeral: true);
        using var lease = await DiscordCreation.EnterGuildAsync(Context.Guild.Id);
        Category? category = await GetCategory(socketCategory, Context.Guild);
        if (category is null)
        {
            await FollowupAsync("That category is not registered!", ephemeral: true);
            return;
        }

        if (gameId < 0)
        {
            await FollowupAsync("The Steam game ID cannot be negative.", ephemeral: true);
            return;
        }

        category = await _database.SetGameAsync(category, gameId);
        if (category is null)
        {
            await FollowupAsync("This registration was removed or is being cleaned up.", ephemeral: true);
            return;
        }

        await NotifySavedAsync(category, $"Updated the Steam game ID for {category.Name} to {gameId}.");
    }
}
