// -----------------------------------------------------------------------
// <copyright file="CreateCommand.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Commands.CategoryCommands;

using BaroBot.Database.Models;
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
    /// <returns>A <see cref="Task"/> representing the asynchronous operation.</returns>
    [SlashCommand("create", "Creates a new category")]
    public async Task Create(
        [Summary("name", "The name of the category")]
        string name,
        [Summary("text-channel", "The name of the text channel")]
        string textChannel = "game-owners",
        [Summary("voice-channel", "The name of the voice channel")]
        string voiceChannel = "Main Chat")
    {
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
}