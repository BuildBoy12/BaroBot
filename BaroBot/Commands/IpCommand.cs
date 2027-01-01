// -----------------------------------------------------------------------
// <copyright file="IpCommand.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Commands;

using BaroBot.Database.Domain;
using BaroBot.Services;
using Discord.Interactions;
using Discord.WebSocket;

/// <summary>
/// Contains the ip command.
/// </summary>
public class IpCommand : InteractionModuleBase<SocketInteractionContext>
{
    private readonly DatabaseService _database;

    /// <summary>
    /// Initializes a new instance of the <see cref="IpCommand"/> class.
    /// </summary>
    /// <param name="database">An instance of the <see cref="DatabaseService"/> class.</param>
    public IpCommand(DatabaseService database)
    {
        _database = database;
    }

    /// <summary>
    /// Handles execution of the ip command.
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation.</returns>
    [RequireContext(ContextType.Guild)]
    [SlashCommand("ip", "Retrieves the ip for the game server of the category")]
    public async Task Execute()
    {
        await DeferAsync();
        if (Context.Channel is not SocketGuildChannel guildChannel)
        {
            await FollowupAsync("This command must be executed in the target category.");
            return;
        }

        SocketCategoryChannel? categoryChannel = Context.Guild.CategoryChannels.FirstOrDefault(category => category.Channels.Any(channel => channel.Id == guildChannel.Id));
        if (categoryChannel is null)
        {
            await FollowupAsync("Unable to locate the target category.");
            return;
        }

        Category? category = await _database.FetchOneAsync<Category>(category => category.CategoryId == categoryChannel.Id && category.GuildId == Context.Guild.Id);
        if (category is null || category.PendingAction is not null)
        {
            await FollowupAsync("Unable to locate the target category.");
            return;
        }

        if (category.Ip is null)
        {
            await FollowupAsync("An IP is not set for this category.");
            return;
        }

        string? connectionString = await category.RetrieveIpAsync();
        if (string.IsNullOrEmpty(connectionString))
        {
            await FollowupAsync("Unable to resolve the current IP.");
            return;
        }

        await FollowupAsync(connectionString);
    }
}
