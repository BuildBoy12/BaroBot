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
    private readonly IEventDispatcher _dispatcher;

    /// <summary>
    /// Initializes a new instance of the <see cref="CategoryCommand"/> class.
    /// </summary>
    /// <param name="database">An instance of the <see cref="DatabaseService"/> class.</param>
    /// <param name="client">An instance of the <see cref="DiscordSocketClient"/> class.</param>
    /// <param name="eventDispatcher">An instance of the <see cref="IEventDispatcher"/>.</param>
    public CategoryCommand(DatabaseService database, DiscordSocketClient client, IEventDispatcher eventDispatcher)
    {
        _database = database;
        _client = client;
        _dispatcher = eventDispatcher;
    }

    private Category? GetCategory(SocketCategoryChannel categoryChannel, SocketGuild guild)
    {
        return _database.FetchOne<Category>(category =>
            category.CategoryId == categoryChannel.Id && category.GuildId == guild.Id);
    }

    private Category? GetCategory(string categoryName, SocketGuild guild)
    {
        return _database.FetchOne<Category>(category =>
            string.Equals(category.Name, categoryName, StringComparison.OrdinalIgnoreCase) && category.GuildId == guild.Id);
    }

    private Category? GetCategory(IRole role, SocketGuild guild)
    {
        return _database.FetchOne<Category>(category =>
            category.RoleId == role.Id && category.GuildId == guild.Id);
    }
}