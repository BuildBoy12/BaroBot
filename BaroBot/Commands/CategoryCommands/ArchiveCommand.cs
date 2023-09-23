// -----------------------------------------------------------------------
// <copyright file="ArchiveCommand.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Commands.CategoryCommands;

using BaroBot.Database.Domain;
using Discord;
using Discord.Interactions;
using Discord.WebSocket;

public partial class CategoryCommand
{
    /// <summary>
    /// Archives the specified category.
    /// </summary>
    /// <param name="socketCategory">The category to archive.</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation.</returns>
    [SlashCommand("archive", "Archives the specified category")]
    public async Task Archive(SocketCategoryChannel socketCategory)
    {
        Category? category = GetCategory(socketCategory, Context.Guild);
        if (category == null)
        {
            await RespondAsync("That category is not registered!");
            return;
        }

        GuildConfig? guildConfig = _database.FetchOne<GuildConfig>(config => config.GuildId == Context.Guild.Id);
        if (guildConfig is null)
        {
            guildConfig = new GuildConfig(Context.Guild);
            _database.Save(guildConfig);
        }

        if (guildConfig.ArchiveCategoryId == 0 ||
            Context.Guild.GetCategoryChannel(guildConfig.ArchiveCategoryId) is not SocketCategoryChannel archiveCategory)
        {
            await RespondAsync("The archive category is not set.");
            return;
        }

        foreach (SocketGuildChannel channel in socketCategory.Channels)
        {
            await channel.ModifyAsync(properties => properties.CategoryId = archiveCategory.Id);
            await StripChannelPermissions(channel);
        }

        await socketCategory.DeleteAsync();
        SocketRole? role = Context.Guild.GetRole(category.RoleId);
        if (role is not null)
            await role.DeleteAsync();

        _database.Delete(category);
        await RespondAsync($"Category {category.Name} has been archived.");
    }

    private static async Task StripChannelPermissions(SocketGuildChannel channel)
    {
        foreach (Overwrite permissionOverwrite in channel.PermissionOverwrites.ToList())
        {
            dynamic targetObject = permissionOverwrite.TargetType == PermissionTarget.Role
                ? channel.Guild.GetRole(permissionOverwrite.TargetId)
                : channel.Guild.GetUser(permissionOverwrite.TargetId);

            await channel.RemovePermissionOverwriteAsync(targetObject);
        }

        await channel.AddPermissionOverwriteAsync(channel.Guild.EveryoneRole, new OverwritePermissions(viewChannel: PermValue.Deny));
    }
}