// -----------------------------------------------------------------------
// <copyright file="RoleCommand.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Commands.RoleCommands;

using BaroBot.API;
using BaroBot.Database.Domain;
using BaroBot.Services;
using Discord;
using Discord.Interactions;
using Discord.WebSocket;

/// <summary>
/// Contains commands related to managing self-roles.
/// </summary>
[RequireContext(ContextType.Guild)]
[Group("role", "Commands related to managing self-roles")]
public partial class RoleCommand : InteractionModuleBase<SocketInteractionContext>
{
    private readonly DatabaseService _database;

    /// <summary>
    /// Initializes a new instance of the <see cref="RoleCommand"/> class.
    /// </summary>
    /// <param name="database">An instance of the <see cref="DatabaseService"/> class.</param>
    public RoleCommand(DatabaseService database)
    {
        _database = database;
    }

    /// <summary>
    /// Builds the list of approved game roles, marking the roles a guild member already has.
    /// </summary>
    /// <param name="user">The user requesting the list.</param>
    /// <returns>A task that returns the role list embed or <see langword="null"/> if no role qualifies.</returns>
    private async Task<Embed?> AvailableRoles(SocketUser user)
    {
        IEnumerable<Category> categories = await _database.FetchAsync<Category>(category => category.GuildId == Context.Guild.Id);
        Category[] enumerable = categories.Where(c => GameRolePolicy.Resolve(Context.Guild, c) is not null).ToArray();
        if (enumerable.Length == 0)
            return null;

        IOrderedEnumerable<Category> sortedCategories = enumerable.OrderBy(category => category.Name, StringComparer.OrdinalIgnoreCase);

        IEnumerable<string> availableRoles = user is SocketGuildUser guildUser
            ? sortedCategories.Select(category => (guildUser.Roles.Any(role => role.Id == category.RoleId) ? '✅' : '❌') + " | " + category.Name)
            : sortedCategories.Select(category => category.Name);

        return new EmbedBuilder()
            .WithTitle("Available Roles")
            .WithDescription(MessageLoggingService.Fit(string.Join(Environment.NewLine, availableRoles)))
            .WithColor(Color.Red)
            .WithFooter("Use '/role toggle (name)' to add or remove a role")
            .Build();
    }
}
