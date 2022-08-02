// -----------------------------------------------------------------------
// <copyright file="RoleCommand.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Commands;

using BaroBot.Database;
using BaroBot.Database.Collections;
using BaroBot.Database.Models;
using Discord;
using Discord.Interactions;
using Discord.WebSocket;

/// <summary>
/// Contains commands related to managing self-roles.
/// </summary>
[Group("role", "Commands related to managing self-roles")]
public class RoleCommand : InteractionModuleBase<SocketInteractionContext>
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

    /// <summary>
    /// Lists all roles that are available to toggle.
    /// </summary>
    /// <returns>>A <see cref="Task"/> representing the asynchronous operation.</returns>
    [SlashCommand("list", "Lists all available roles")]
    public async Task List()
    {
        if (Context.Guild == null)
        {
            await RespondAsync("You must use this command in a server!");
            return;
        }

        Embed? availableRoles = AvailableRoles();
        if (availableRoles != null)
        {
            await RespondAsync(embed: availableRoles);
            return;
        }

        await RespondAsync("There are no toggleable roles available in this server.");
    }

    /// <summary>
    /// Adds or removes the specified role from a user.
    /// </summary>
    /// <param name="role">The role to toggle.</param>
    /// <returns>>A <see cref="Task"/> representing the asynchronous operation.</returns>
    [SlashCommand("toggle", "Adds or removes a role")]
    public async Task Toggle([Summary("role", "The role to add or remove")] IRole role)
    {
        if (Context.Guild == null)
        {
            await RespondAsync("You must use this command in a server!");
            return;
        }

        Category? category = categoryCollection.Get(role.Name, Context.Guild);
        if (category == null)
        {
            Embed? availableRoles = AvailableRoles();
            if (availableRoles == null)
            {
                await RespondAsync("There are no toggleable roles available in this server.");
                return;
            }

            await RespondAsync(embed: availableRoles);
            return;
        }

        SocketGuildUser socketGuildUser = Context.Guild.GetUser(Context.User.Id);
        if (socketGuildUser.Roles.Contains(role))
        {
            await socketGuildUser.RemoveRoleAsync(role);
            await RespondAsync("Role removed successfully.");
        }
        else
        {
            await socketGuildUser.AddRoleAsync(role);
            await RespondAsync("Role added successfully.");
        }
    }

    private Embed? AvailableRoles()
    {
        IEnumerable<Category> categories = categoryCollection.Get(Context.Guild);
        IEnumerable<string?> availableRoles = categories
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