// -----------------------------------------------------------------------
// <copyright file="IpCommand.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Commands;

using BaroBot.Database;
using BaroBot.Database.Collections;
using BaroBot.Database.Models;
using Discord.Interactions;
using Discord.WebSocket;

/// <summary>
/// Contains the ip command.
/// </summary>
public class IpCommand : InteractionModuleBase<SocketInteractionContext>
{
    private readonly CategoryCollection categoryCollection;

    /// <summary>
    /// Initializes a new instance of the <see cref="IpCommand"/> class.
    /// </summary>
    /// <param name="database">An instance of the <see cref="Database"/> class.</param>
    public IpCommand(Database database)
    {
        categoryCollection = database.GetCollection<CategoryCollection>();
    }

    /// <summary>
    /// Handles execution of the ip command.
    /// </summary>
    /// <returns>>A <see cref="Task"/> representing the asynchronous operation.</returns>
    [SlashCommand("ip", "Retrieves the ip for the game server of the category")]
    public async Task Execute()
    {
        if (Context.Channel is not SocketGuildChannel guildChannel)
        {
            await RespondAsync("This command must be executed in the target category.");
            return;
        }

        SocketCategoryChannel? categoryChannel = Context.Guild.CategoryChannels.FirstOrDefault(category => category.Channels.Any(channel => channel.Id == guildChannel.Id));
        if (categoryChannel is null)
        {
            await RespondAsync("Unable to locate the target category.");
            return;
        }

        Category? category = categoryCollection.Get(categoryChannel, Context.Guild);
        if (category is null)
        {
            await RespondAsync("Unable to locate the target category.");
            return;
        }

        if (category.ServerIp is null)
        {
            await RespondAsync("An IP is not set for this category.");
            return;
        }

        string? connectionString = await category.ServerIp.RetrieveConnectionStringAsync();
        if (string.IsNullOrEmpty(connectionString))
        {
            await RespondAsync("Unable to resolve the current IP.");
            return;
        }

        await RespondAsync(connectionString);
    }
}