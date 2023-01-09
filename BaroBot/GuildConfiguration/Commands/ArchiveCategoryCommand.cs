// -----------------------------------------------------------------------
// <copyright file="ArchiveCategoryCommand.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.GuildConfiguration.Commands;

using BaroBot.Database.Models;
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
        GuildConfig guildConfig = configCollection.GetOrCreate(Context.Guild);
        guildConfig.ArchiveCategoryId = category.Id;
        configCollection.Upsert(guildConfig);
        await RespondAsync($"Set '{category.Name}' as the archive category!");
    }
}