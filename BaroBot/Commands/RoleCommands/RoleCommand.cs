// -----------------------------------------------------------------------
// <copyright file="RoleCommand.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Commands.RoleCommands;

using BaroBot.Database;
using BaroBot.Database.Collections;
using BaroBot.Database.Models;
using Discord;
using Discord.Interactions;
using Discord.WebSocket;

/// <summary>
/// Contains commands related to managing self-roles.
/// </summary>
[EnabledInDm(false)]
[Group("role", "Commands related to managing self-roles")]
public partial class RoleCommand : InteractionModuleBase<SocketInteractionContext>
{
    private readonly CategoryCollection categoryCollection;

    /// <summary>
    /// Initializes a new instance of the <see cref="RoleCommand"/> class.
    /// </summary>
    /// <param name="database">An instance of the <see cref="Database"/> class.</param>
    public RoleCommand(Database database)
    {
        categoryCollection = database.GetCollection<CategoryCollection>();
    }

    private Embed? AvailableRoles(SocketUser? user = null)
    {
        IEnumerable<Category> categories = categoryCollection.Get(Context.Guild);
        if (!categories.Any())
            return null;

        IOrderedEnumerable<Category> sortedCategories = categories.OrderBy(category => category.Name, StringComparer.OrdinalIgnoreCase);
        IEnumerable<string> availableRoles = user is SocketGuildUser guildUser
            ? sortedCategories.Select(category => (guildUser.Roles.Any(role => role.Id == category.RoleId) ? '✅' : '❌') + " | " + category.Name)
            : sortedCategories.Select(category => category.Name);

        if (!availableRoles.Any())
            return null;

        return new EmbedBuilder()
            .WithTitle("Available Roles")
            .WithDescription(string.Join(Environment.NewLine, availableRoles))
            .WithColor(Color.Red)
            .Build();
    }
}