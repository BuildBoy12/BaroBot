// -----------------------------------------------------------------------
// <copyright file="RemoveCommand.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Commands.CategoryCommands;

using BaroBot.API;
using BaroBot.Database.Domain;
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
        await DeferAsync(ephemeral: true);
        await RemoveCore(await GetCategory(socketCategory, Context.Guild), confirm);
    }

    private async Task RemoveCore(Category? category, string confirm)
    {
        if (category is null)
        {
            await FollowupAsync("That category is not registered.", ephemeral: true);
            return;
        }

        if (!category.BotOwned)
        {
            await _database.DeleteAsync(category);
            await FollowupAsync("Unlinked the registration. The Discord category, channels and role were kept.", ephemeral: true);
            return;
        }

        if (confirm != category.CategoryId.ToString())
        {
            await FollowupAsync($"This will delete {category.Name}, every child channel and its role. Check the contents, then repeat with confirm set to {category.CategoryId}.", ephemeral: true);
            return;
        }

        if (!CanManageOwned(category) || !await category.DeleteAsync(_client))
        {
            await FollowupAsync("Check ownership, channel permissions and the role hierarchy.", ephemeral: true);
            return;
        }

        await _database.DeleteAsync(category);
        await FollowupAsync("Removed the category.", ephemeral: true);
    }

    private bool CanManageOwned(Category category) =>
        category.BotOwned && category.GuildId == Context.Guild.Id &&
        Context.User is SocketGuildUser caller &&
        GameRolePolicy.ResolveOwned(Context.Guild, category) is { } role &&
        GameRolePolicy.CanManage(Context.Guild, caller, role) &&
        Context.Guild.GetCategoryChannel(category.CategoryId) is { } parent &&
        GameRolePolicy.CanManageChannel(caller, parent) &&
        parent.Channels.All(child => GameRolePolicy.CanManageChannel(caller, child));
}
