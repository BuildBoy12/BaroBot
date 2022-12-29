// -----------------------------------------------------------------------
// <copyright file="ImportCommand.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Commands.CategoryCommands;

using BaroBot.Database.Models;
using Discord;
using Discord.Interactions;
using Discord.WebSocket;

public partial class CategoryCommand
{
    /// <summary>
    /// Imports a preexisting category into the database.
    /// </summary>
    /// <param name="socketCategory">The category to import.</param>
    /// <param name="role">The role to correlate with the category.</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation.</returns>
    [SlashCommand("import", "Imports a preexisting category")]
    public async Task Import(
        [Summary("category", "The category to import")]
        SocketCategoryChannel socketCategory,
        [Summary("role", "The role to correlate with the category")]
        IRole role)
    {
        Category? category = categoryCollection.Get(socketCategory, Context.Guild);
        if (category != null)
        {
            await RespondAsync("That category is already registered!");
            return;
        }

        category = categoryCollection.Get(role, Context.Guild);
        if (category != null)
        {
            await RespondAsync("That role is already registered!");
            return;
        }

        categoryCollection.Add(new Category(socketCategory, role));
        await RespondAsync($"Category '{socketCategory.Name}' imported!");
    }
}