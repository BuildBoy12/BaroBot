// -----------------------------------------------------------------------
// <copyright file="CategoryCommand.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Commands.CategoryCommands;

using BaroBot.Database.Domain;
using BaroBot.Events;
using BaroBot.Services;
using Discord;
using Discord.Interactions;
using Discord.WebSocket;

/// <summary>
/// Contains commands related to managing categories.
/// </summary>
[RequireContext(ContextType.Guild)]
[Group("category", "Commands related to managing categories")]
public partial class CategoryCommand : InteractionModuleBase<SocketInteractionContext>
{
    private readonly DatabaseService _database;
    private readonly DiscordSocketClient _client;
    private readonly EnvironmentConfig _environmentConfig;
    private readonly IEventDispatcher _eventDispatcher;
    private readonly SteamLinkService _steamLinkService;

    /// <summary>
    /// Initializes a new instance of the <see cref="CategoryCommand"/> class.
    /// </summary>
    /// <param name="database">An instance of the <see cref="DatabaseService"/> class.</param>
    /// <param name="client">An instance of the <see cref="DiscordSocketClient"/> class.</param>
    /// <param name="environmentConfig">An instance of the <see cref="EnvironmentConfig"/> class.</param>
    /// <param name="eventEventDispatcher">An instance of the <see cref="IEventDispatcher"/>.</param>
    /// <param name="steamLinkService">An instance of the <see cref="SteamLinkService"/>.</param>
    public CategoryCommand(DatabaseService database, DiscordSocketClient client, EnvironmentConfig environmentConfig, IEventDispatcher eventEventDispatcher, SteamLinkService steamLinkService)
    {
        _database = database;
        _client = client;
        _environmentConfig = environmentConfig;
        _eventDispatcher = eventEventDispatcher;
        _steamLinkService = steamLinkService;
    }

    private async Task<Category?> GetCategory(SocketCategoryChannel categoryChannel, SocketGuild guild)
    {
        return await _database.FetchOneAsync<Category>(category =>
            category.CategoryId == categoryChannel.Id && category.GuildId == guild.Id);
    }

    private async Task<Category?> GetCategory(string categoryName, SocketGuild guild)
    {
        return await _database.FetchOneAsync<Category>(category =>
             category.Name.ToLower() == categoryName.ToLower() && category.GuildId == guild.Id);
    }

    private async Task<Category?> GetCategory(IRole role, SocketGuild guild)
    {
        return await _database.FetchOneAsync<Category>(category =>
            category.RoleId == role.Id && category.GuildId == guild.Id);
    }
}