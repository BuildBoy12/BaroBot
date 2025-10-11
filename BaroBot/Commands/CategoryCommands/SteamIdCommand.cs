// -----------------------------------------------------------------------
// <copyright file="SteamIdCommand.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Commands.CategoryCommands;

using BaroBot.Database.Domain;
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
        Category? category = GetCategory(socketCategory, Context.Guild);
        if (category is null)
        {
            await RespondAsync("That category is not registered!");
            return;
        }

        category.GameId = gameId;
        _database.Update(category);

        await RespondAsync($"Category {category.Name}'s game id is now {category.GameId}");
    }
}