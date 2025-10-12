// -----------------------------------------------------------------------
// <copyright file="RemoveCommand.cs" company="Build">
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
    /// Removes a category that matches the supplied name.
    /// </summary>
    /// <param name="socketCategory">The category to remove.</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation.</returns>
    [SlashCommand("remove", "Deletes a category")]
    public async Task Remove(
        [Summary("category", "The category to remove")]
        SocketCategoryChannel socketCategory)
    {
        Category? category = await GetCategory(socketCategory, Context.Guild);
        if (category == null)
        {
            await RespondAsync("That category is not registered!");
            return;
        }

        await _database.DeleteAsync(category);
        if (!await category.DeleteAsync(_client))
        {
            await RespondAsync("An error occurred while deleting the category.");
            return;
        }

        await _database.DeleteAsync(category);
        await RespondAsync($"Category '{category.Name}' removed!");
    }

    /// <summary>
    /// Removes a category that matches the supplied name.
    /// </summary>
    /// <param name="socketCategory">The category to remove.</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation.</returns>
    [SlashCommand("remove-by-name", "Deletes a category")]
    public async Task Remove(
        [Summary("category", "The category to remove")]
        string socketCategory)
    {
        Category? category = await GetCategory(socketCategory, Context.Guild);
        if (category == null)
        {
            await RespondAsync("That category is not registered!");
            return;
        }

        if (!await category.DeleteAsync(_client))
        {
            await RespondAsync("An error occurred while deleting the category.");
            return;
        }

        await _database.DeleteAsync(category);
        await RespondAsync($"Category '{category.Name}' removed!");
    }
}