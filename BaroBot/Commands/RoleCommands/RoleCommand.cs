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
        categoryCollection = database.GetCollection<CategoryCollection>()!;
    }

    private Embed? AvailableRoles()
    {
        IEnumerable<Category> categories = categoryCollection.Get(Context.Guild);
        IOrderedEnumerable<string> availableRoles = categories
            .Select(category => category.Name)
            .OrderBy(name => name, StringComparer.OrdinalIgnoreCase);

        if (!availableRoles.Any())
            return null;

        return new EmbedBuilder()
            .WithTitle("Available Roles")
            .WithDescription(string.Join(Environment.NewLine, availableRoles))
            .WithColor(Color.Red)
            .Build();
    }
}