// -----------------------------------------------------------------------
// <copyright file="ArchiveCategoryCommand.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.GuildConfiguration.Commands;

using BaroBot.Database.Domain;
using BaroBot.Services;
using Discord.Interactions;
using Discord.WebSocket;

public partial class ConfigureCommand
{
    /// <summary>
    /// Sets the category that holds archived channels.
    /// </summary>
    /// <param name="category">The category to use.</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation.</returns>
    [SlashCommand("archive-category", "Sets the category to move archived channels to")]
    public async Task ArchiveCategory(
        [Summary("category", "The category to move archived channels to")]
        SocketCategoryChannel category)
    {
        await DeferAsync(ephemeral: true);
        using var lease = await DiscordCreation.EnterGuildAsync(Context.Guild.Id);
        var registration = await database.FetchOneAsync<Category>(
            row => row.GuildId == Context.Guild.Id && row.CategoryId == category.Id);
        if (!CategoryCleanup.AllowsDestination(registration))
        {
            await FollowupAsync("Use a dedicated archive outside managed game categories.", ephemeral: true);
            return;
        }

        await database.SetDestinationAsync(Context.Guild.Id, DatabaseService.Destination.Archive, category.Id);
        await FollowupAsync($"Set '{category.Name}' as the archive category!", ephemeral: true);
    }
}
