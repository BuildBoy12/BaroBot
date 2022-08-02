// -----------------------------------------------------------------------
// <copyright file="RoleCommand.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.SlashCommands;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using API;
using Discord;
using Discord.Interactions;
using Discord.WebSocket;

/// <inheritdoc />
[Group("role", "Commands to manage roles")]
public class RoleCommand : CategorizedCommandModule
{
    /// <inheritdoc />
    public override string Category { get; set; } = "Base";

    /// <summary>
    /// Lists all available roles.
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation.</returns>
    [SlashCommand("list", "Lists all available roles")]
    public async Task Execute()
    {
        if (Context.Guild == null)
        {
            await RespondAsync("You must use this command in a server!");
            return;
        }

        await ShowAvailableRoles();
    }

    /// <summary>
    /// Assigns or removes a role from a user.
    /// </summary>
    /// <param name="role">The role to toggle.</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation.</returns>
    [SlashCommand("toggle", "Adds or removes a role")]
    public async Task Execute([Summary("Role", "The role to add or remove")] IRole role)
    {
        if (Context.Guild == null)
        {
            await RespondAsync("You must use this command in a server!");
            return;
        }

        Category category = API.Category.Get(role.Name);
        if (category == null || category.GuildId != Context.Guild.Id)
        {
            await ShowAvailableRoles();
            return;
        }

        await Context.Guild.DownloadUsersAsync();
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

    private async Task ShowAvailableRoles()
    {
        IEnumerable<string> availableRoles = API.Category.GetAll()
            .Where(category => category.GuildId == Context.Guild.Id)
            .Select(category => category.Name)
            .OrderBy(name => name, StringComparer.OrdinalIgnoreCase);

        await RespondAsync(embed: new EmbedBuilder()
            .WithTitle("Available Roles")
            .WithDescription(string.Join(Environment.NewLine, availableRoles))
            .WithColor(Color.Red)
            .WithFooter($"Type {Bot.Config.Prefix}role <role> to give or remove a role.").Build());
    }
}