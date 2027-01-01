// -----------------------------------------------------------------------
// <copyright file="CreateCommand.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Commands.CategoryCommands;

using BaroBot.Database.Domain;
using BaroBot.Services;
using Discord;
using Discord.Interactions;

public partial class CategoryCommand
{
    /// <summary>
    /// Creates a set of channels using the supplied name.
    /// </summary>
    /// <param name="name">The name of the category.</param>
    /// <param name="textChannel">The name of the text channel.</param>
    /// <param name="voiceChannel">The name of the voice channel.</param>
    /// <param name="gameId">The Steam app ID associated with the category, or zero for no game.</param>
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
        name = name.Trim();
        if (name.Length is < 1 or > 100 || string.IsNullOrWhiteSpace(textChannel) ||
            string.IsNullOrWhiteSpace(voiceChannel) || textChannel.Length > 100 || voiceChannel.Length > 100 || gameId < 0)
        {
            await FollowupAsync("Use names of 1 to 100 characters and a nonnegative Steam game ID.", ephemeral: true);
            return;
        }

        var guild = Context.Guild;
        Category category;
        using (await DiscordCreation.EnterGuildAsync(guild.Id))
        {
            if (await GetCategory(name, guild) is not null)
            {
                await FollowupAsync("A category with that name already exists!", ephemeral: true);
                return;
            }

            await using var creation = new DiscordCreation(guild.Id, _logger);
            var role = await guild.CreateRoleAsync(name, isMentionable: true, permissions: GuildPermissions.None);
            creation.Track(role.Id, () => DiscordCreation.UndoRoleAsync(guild, role));

            var parent = await guild.CreateCategoryChannelAsync(name);
            creation.Track(parent.Id, () => DiscordCreation.UndoParentAsync(guild, parent));

            List<Overwrite> permissions = new()
            {
                new(guild.EveryoneRole.Id, PermissionTarget.Role, new OverwritePermissions(viewChannel: PermValue.Deny)),
                new(role.Id, PermissionTarget.Role, new OverwritePermissions(viewChannel: PermValue.Allow)),
                new(guild.CurrentUser.Id, PermissionTarget.User, new OverwritePermissions(viewChannel: PermValue.Allow)),
            };
            var text = await guild.CreateTextChannelAsync(textChannel, properties =>
            {
                properties.CategoryId = parent.Id;
                properties.PermissionOverwrites = permissions;
            });
            creation.Track(text.Id, () => DiscordCreation.UndoChannelAsync(guild, text, parent.Id));

            var voice = await guild.CreateVoiceChannelAsync(voiceChannel, properties =>
            {
                properties.CategoryId = parent.Id;
                properties.PermissionOverwrites = permissions;
            });
            creation.Track(voice.Id, () => DiscordCreation.UndoChannelAsync(guild, voice, parent.Id));

            category = new Category(parent, role, gameId);
            await creation.SaveAsync(
                () => _database.SaveAsync(category),
                async () => await _database.FetchOneAsync<Category>(
                    x => x.GuildId == guild.Id && x.CategoryId == parent.Id && x.RoleId == role.Id) is not null);
        }

        await NotifySavedAsync(category, $"Category '{category.Name}' created!");
    }
}
