// -----------------------------------------------------------------------
// <copyright file="ArchiveCommand.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Commands.CategoryCommands;

using BaroBot.API;
using BaroBot.Database.Domain;
using Discord;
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
        await DeferAsync(ephemeral: true);
        var category = await GetCategory(socketCategory, Context.Guild);
        var config = await _database.FetchOneAsync<GuildConfig>(x => x.GuildId == Context.Guild.Id);
        if (category is null || !CanManageOwned(category))
        {
            await FollowupAsync("Check bot ownership, role hierarchy, and management access to the source and all children. Imports can only be unlinked.", ephemeral: true);
            return;
        }

        if (config is null || config.ArchiveCategoryId == socketCategory.Id ||
            Context.Guild.GetCategoryChannel(config.ArchiveCategoryId) is not { } destination)
        {
            await FollowupAsync("Configure a different archive category first.", ephemeral: true);
            return;
        }

        if (Context.User is not SocketGuildUser caller || !GameRolePolicy.CanManageChannel(caller, destination))
        {
            await FollowupAsync("Both you and the bot need access to manage the archive category and its permissions.", ephemeral: true);
            return;
        }

        if (confirm != socketCategory.Id.ToString())
        {
            await FollowupAsync($"The archive replaces channel permissions and removes the original category and role. Repeat with confirm set to {socketCategory.Id}.", ephemeral: true);
            return;
        }

        foreach (var channel in socketCategory.Channels.ToArray())
        {
            await channel.ModifyAsync(properties =>
            {
                properties.CategoryId = destination.Id;
                properties.PermissionOverwrites = new List<Overwrite>
                {
                    new(Context.Guild.EveryoneRole.Id, PermissionTarget.Role, new OverwritePermissions(viewChannel: PermValue.Deny)),
                    new(Context.Guild.CurrentUser.Id, PermissionTarget.User, new OverwritePermissions(viewChannel: PermValue.Allow)),
                };
            });
        }

        await socketCategory.DeleteAsync();
        if (Context.Guild.GetRole(category.RoleId) is { } role)
            await role.DeleteAsync();

        await _database.DeleteAsync(category);
        await FollowupAsync("Archived the category.", ephemeral: true);
    }
}
