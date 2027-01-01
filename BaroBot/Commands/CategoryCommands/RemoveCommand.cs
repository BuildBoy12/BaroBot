// -----------------------------------------------------------------------
// <copyright file="RemoveCommand.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Commands.CategoryCommands;

using Discord.Interactions;
using Discord.WebSocket;

public partial class CategoryCommand
{
    /// <summary>
    /// Removes a category that matches the supplied name.
    /// </summary>
    /// <param name="socketCategory">The category to remove.</param>
    /// <param name="confirm">The ID of the category to confirm the operation.</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation.</returns>
    [SlashCommand("remove", "Unlink an import or remove a bot-owned category after confirmation")]
    public async Task Remove(
        [Summary("category", "The category to remove")] SocketCategoryChannel socketCategory,
        [Summary("confirm", "Paste the category ID to confirm deleting the category, all children and role")] string confirm = "")
    {
        await CleanupAsync(socketCategory.Id, "remove", confirm, false);
    }
}
