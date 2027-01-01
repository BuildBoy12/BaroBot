// -----------------------------------------------------------------------
// <copyright file="ArchiveCommand.cs" company="Build">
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
    /// Moves channels privately, then removes the old category and its dedicated role.
    /// </summary>
    /// <param name="socketCategory">The category to archive.</param>
    /// <param name="confirm">The ID of the category to confirm the operation.</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation.</returns>
    [SlashCommand("archive", "Privately archive a bot-created category and remove its original role")]
    public async Task Archive(
        [Summary("category", "Category to archive")] SocketCategoryChannel socketCategory,
        [Summary("confirm", "Paste the source ID to confirm the move and original role deletion")] string confirm = "")
    {
        await CleanupAsync(socketCategory.Id, "archive", confirm, false);
    }
}
