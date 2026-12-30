// -----------------------------------------------------------------------
// <copyright file="SteamIdCommand.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Commands.CategoryCommands;

using BaroBot.Database.Domain;
using BaroBot.Events.Events;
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
        Category? category = await GetCategory(socketCategory, Context.Guild);
        if (category is null)
        {
            await FollowupAsync("That category is not registered!", ephemeral: true);
            return;
        }

        category.GameId = gameId;
        await _database.UpdateAsync(category);

        await _eventDispatcher.RaiseCategoryCreatedAsync(new CategoryCreatedEvent(category));

        await FollowupAsync($"Category {category.Name}'s game id is now {category.GameId}", ephemeral: true);
    }
}