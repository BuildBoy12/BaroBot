// -----------------------------------------------------------------------
// <copyright file="ToggleCommand.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Commands.RoleCommands;

using BaroBot.Database.Domain;
using Discord;
using Discord.Interactions;
using Discord.WebSocket;

public partial class RoleCommand
{
    /// <summary>
    /// Adds or removes the specified role from a user.
    /// </summary>
    /// <param name="role">The role to toggle.</param>
    /// <returns>>A <see cref="Task"/> representing the asynchronous operation.</returns>
    [SlashCommand("toggle", "Adds or removes a role")]
    public async Task Toggle([Summary("role", "The role to add or remove")] IRole role)
    {
        if (Context.Guild is null)
        {
            await RespondAsync("This command must be ran in a server.");
            return;
        }

        Category? category = await _database.FetchOneAsync<Category>(category => category.RoleId == role.Id && category.GuildId == Context.Guild.Id);
        if (category == null)
        {
            Embed? availableRoles = await AvailableRoles(Context.User);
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
}