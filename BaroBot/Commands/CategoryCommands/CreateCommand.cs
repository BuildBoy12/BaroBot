// -----------------------------------------------------------------------
// <copyright file="CreateCommand.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Commands.CategoryCommands;

using BaroBot.Database.Domain;
using BaroBot.Events.Events;
using Discord;
using Discord.Interactions;
using Discord.Rest;

public partial class CategoryCommand
{
    /// <summary>
    /// Creates a set of channels using the supplied name.
    /// </summary>
    /// <param name="name">The name of the category.</param>
    /// <param name="textChannel">The name of the text channel.</param>
    /// <param name="voiceChannel">The name of the voice channel.</param>
    /// <param name="gameId">The id of the steam game this category is associated with.</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation.</returns>
    [SlashCommand("create", "Creates a new category")]
    public async Task Create(
        [Summary("name", "The name of the category")]
        string name,
        [Summary("text-channel", "The name of the text channel")]
        string textChannel = "game-owners",
        [Summary("voice-channel", "The name of the voice channel")]
        string voiceChannel = "Main Chat",
        [Summary("game-id", "The ID of the steam game this category is associated with")]
        int gameId = 0)
    {
        await DeferAsync(ephemeral: true);
        Category? existingCategory = await GetCategory(name, Context.Guild);
        if (existingCategory != null)
        {
            await FollowupAsync("A category with that name already exists!", ephemeral: true);
            return;
        }

        RestRole restRole = await Context.Guild.CreateRoleAsync(name, isMentionable: true, permissions: GuildPermissions.None);
        RestCategoryChannel restCategory = await Context.Guild.CreateCategoryChannelAsync(name);
        await Context.Guild.CreateTextChannelAsync(textChannel, properties =>
        {
            properties.CategoryId = restCategory.Id;
            properties.PermissionOverwrites = new List<Overwrite>
            {
                new(Context.Guild.EveryoneRole.Id, PermissionTarget.Role, new OverwritePermissions(viewChannel: PermValue.Deny)),
                new(restRole.Id, PermissionTarget.Role, new OverwritePermissions(viewChannel: PermValue.Allow)),
                new(Context.Guild.CurrentUser.Id, PermissionTarget.User, new OverwritePermissions(viewChannel: PermValue.Allow)),
            };
        });

        await Context.Guild.CreateVoiceChannelAsync(voiceChannel, properties =>
        {
            properties.CategoryId = restCategory.Id;
            properties.PermissionOverwrites = new List<Overwrite>
            {
                new(Context.Guild.EveryoneRole.Id, PermissionTarget.Role, new OverwritePermissions(viewChannel: PermValue.Deny)),
                new(restRole.Id, PermissionTarget.Role, new OverwritePermissions(viewChannel: PermValue.Allow)),
                new(Context.Guild.CurrentUser.Id, PermissionTarget.User, new OverwritePermissions(viewChannel: PermValue.Allow)),
            };
        });

        Category category = new Category(restCategory, restRole, gameId);
        await _database.SaveAsync(category);
        await _eventDispatcher.RaiseCategoryCreatedAsync(new CategoryCreatedEvent(category));

        await FollowupAsync($"Category '{name}' created!", ephemeral: true);
    }
}