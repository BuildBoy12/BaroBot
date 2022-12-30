// -----------------------------------------------------------------------
// <copyright file="CategoryCommand.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Commands.CategoryCommands;

using BaroBot.Database;
using BaroBot.Database.Collections;
using Discord.Interactions;
using Discord.WebSocket;

/// <summary>
/// Contains commands related to managing categories.
/// </summary>
[EnabledInDm(false)]
[Group("category", "Commands related to managing categories")]
public partial class CategoryCommand : InteractionModuleBase<SocketInteractionContext>
{
    private readonly CategoryCollection categoryCollection;
    private readonly GuildConfigurationCollection configCollection;
    private readonly DiscordSocketClient client;

    /// <summary>
    /// Initializes a new instance of the <see cref="CategoryCommand"/> class.
    /// </summary>
    /// <param name="database">An instance of the <see cref="Database"/> class.</param>
    /// <param name="client">An instance of the <see cref="DiscordSocketClient"/> class.</param>
    public CategoryCommand(Database database, DiscordSocketClient client)
    {
        categoryCollection = database.GetCollection<CategoryCollection>();
        configCollection = database.GetCollection<GuildConfigurationCollection>();
        this.client = client;
    }
}