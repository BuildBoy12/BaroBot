// -----------------------------------------------------------------------
// <copyright file="CategoryCommand.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Commands;

using BaroBot.API;
using BaroBot.Database;
using BaroBot.Database.Collections;
using BaroBot.Models;
using Discord;
using Discord.Interactions;
using Discord.Rest;
using Discord.WebSocket;

/// <summary>
/// Contains commands related to managing categories.
/// </summary>
[Group("category", "Commands related to managing categories")]
public class CategoryCommand : InteractionModuleBase<SocketInteractionContext>
{
    private readonly Config config;
    private readonly CategoryCollection categoryCollection;

    /// <summary>
    /// Initializes a new instance of the <see cref="CategoryCommand"/> class.
    /// </summary>
    /// <param name="config">An instance of the <see cref="Config"/> class.</param>
    /// <param name="database">An instance of the <see cref="Database"/> class.</param>
    public CategoryCommand(Config config, Database database)
    {
        this.config = config;
        categoryCollection = database.GetCollection<CategoryCollection>()!;
    }

    /// <summary>
    /// Creates a set of channels using the supplied name.
    /// </summary>
    /// <param name="name">The name of the category.</param>
    /// <param name="textChannel">The name of the text channel.</param>
    /// <param name="voiceChannel">The name of the voice channel.</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation.</returns>
    [SlashCommand("create", "Creates a new category")]
    public async Task Create(
        [Summary("name", "The name of the category")] string name,
        [Summary("text-channel", "The name of the text channel")] string textChannel = "game-owners",
        [Summary("voice-channel", "The name of the voice channel")] string voiceChannel = "Main Chat")
    {
        if (!Context.User.IsStaff())
        {
            await RespondAsync("You must be a staff member to execute this command.");
            return;
        }

        if (Context.Guild == null)
        {
            await RespondAsync("You must use this command in a server!");
            return;
        }

        if (categoryCollection.Get(name, Context.Guild) != null)
        {
            await RespondAsync("A category with that name already exists!");
            return;
        }

        RestRole restRole = await Context.Guild.CreateRoleAsync(name, isMentionable: true, permissions: GuildPermissions.None);
        RestCategoryChannel restCategory = await Context.Guild.CreateCategoryChannelAsync(name);
        RestTextChannel restTextChannel = await Context.Guild.CreateTextChannelAsync(textChannel, properties =>
        {
            properties.CategoryId = restCategory.Id;
        });

        await restTextChannel.AddPermissionOverwriteAsync(Context.Guild.EveryoneRole, new OverwritePermissions(viewChannel: PermValue.Deny));
        await restTextChannel.AddPermissionOverwriteAsync(restRole, new OverwritePermissions(viewChannel: PermValue.Allow));

        RestVoiceChannel restVoiceChannel = await Context.Guild.CreateVoiceChannelAsync(voiceChannel, properties =>
        {
            properties.CategoryId = restCategory.Id;
        });

        await restVoiceChannel.AddPermissionOverwriteAsync(Context.Guild.EveryoneRole, new OverwritePermissions(viewChannel: PermValue.Deny));
        await restVoiceChannel.AddPermissionOverwriteAsync(restRole, new OverwritePermissions(viewChannel: PermValue.Allow));

        categoryCollection.Add(new Category(restCategory, restRole));
        await RespondAsync($"Category '{name}' created!");
    }

    /// <summary>
    /// Imports a preexisting category into the database.
    /// </summary>
    /// <param name="socketCategory">The category to import.</param>
    /// <param name="role">The role to correlate with the category.</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation.</returns>
    [SlashCommand("import", "Imports a preexisting category")]
    public async Task Import(
        [Summary("category", "The category to import")] SocketCategoryChannel socketCategory,
        [Summary("role", "The role to correlate with the category")] IRole role)
    {
        if (!Context.User.IsStaff())
        {
            await RespondAsync("You must be a staff member to execute this command.");
            return;
        }

        if (Context.Guild == null)
        {
            await RespondAsync("You must use this command in a server!");
            return;
        }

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

    /// <summary>
    /// Removes a category that matches the supplied name.
    /// </summary>
    /// <param name="name">The name of the category.</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation.</returns>
    [SlashCommand("remove", "Deletes a category")]
    public async Task Remove([Summary("name", "The name of the category")] string name)
    {
        if (!Context.User.IsStaff())
        {
            await RespondAsync("You must be a staff member to execute this command.");
            return;
        }

        Category? category = categoryCollection.Get(name, Context.Guild);
        if (category == null)
        {
            await RespondAsync("A category with that name does not exist!");
            return;
        }

        SocketRole? role = Context.Guild.GetRole(category.RoleId);
        if (role != null)
            await role.DeleteAsync();

        SocketCategoryChannel? socketCategory = Context.Guild.GetCategoryChannel(category.CategoryId);
        if (socketCategory != null)
        {
            foreach (SocketGuildChannel? channel in socketCategory.Channels)
                await channel.DeleteAsync();

            await socketCategory.DeleteAsync();
        }

        categoryCollection.Delete(category.Id);
        await RespondAsync($"Category '{name}' removed!");
    }
}