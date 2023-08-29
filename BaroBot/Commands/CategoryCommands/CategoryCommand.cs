// -----------------------------------------------------------------------
// <copyright file="CategoryCommand.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Commands.CategoryCommands;

using BaroBot.Database;
using BaroBot.Database.Domain;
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
    private readonly Database database;
    private readonly DiscordSocketClient client;

    /// <summary>
    /// Initializes a new instance of the <see cref="CategoryCommand"/> class.
    /// </summary>
    /// <param name="database">An instance of the <see cref="Database"/> class.</param>
    /// <param name="client">An instance of the <see cref="DiscordSocketClient"/> class.</param>
    public CategoryCommand(Database database, DiscordSocketClient client)
    {
        this.database = database;
        this.client = client;
    }

    private Category? GetCategory(SocketCategoryChannel categoryChannel, SocketGuild guild)
    {
        return database.FetchOne<Category>(category =>
            category.CategoryId == categoryChannel.Id && category.GuildId == guild.Id);
    }

    private Category? GetCategory(string categoryName, SocketGuild guild)
    {
        return database.FetchOne<Category>(category =>
            string.Equals(category.Name, categoryName, StringComparison.OrdinalIgnoreCase) && category.GuildId == guild.Id);
    }

    private Category? GetCategory(IRole role, SocketGuild guild)
    {
        return database.FetchOne<Category>(category =>
            category.RoleId == role.Id && category.GuildId == guild.Id);
    }
}