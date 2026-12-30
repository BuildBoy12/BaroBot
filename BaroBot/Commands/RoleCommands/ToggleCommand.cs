// -----------------------------------------------------------------------
// <copyright file="ToggleCommand.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Commands.RoleCommands;

using BaroBot.API;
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
        await DeferAsync(ephemeral: true);
        if (Context.Guild is null)
        {
            await FollowupAsync("This command must be ran in a server.", ephemeral: true);
            return;
        }

        Category? category = await _database.FetchOneAsync<Category>(category => category.RoleId == role.Id && category.GuildId == Context.Guild.Id);
        if (category is null || GameRolePolicy.Resolve(Context.Guild, category) is not { } approved)
        {
            Embed? availableRoles = await AvailableRoles(Context.User);
            if (availableRoles == null)
            {
                await FollowupAsync("There are no toggleable roles available in this server.", ephemeral: true);
                return;
            }

            await FollowupAsync(embed: availableRoles, ephemeral: true);
            return;
        }

        SocketGuildUser socketGuildUser = Context.Guild.GetUser(Context.User.Id);
        if (socketGuildUser.Roles.Any(existing => existing.Id == approved.Id))
        {
            await socketGuildUser.RemoveRoleAsync(approved);
            await FollowupAsync("Role removed successfully.", ephemeral: true);
        }
        else
        {
            await socketGuildUser.AddRoleAsync(approved);
            await FollowupAsync("Role added successfully.", ephemeral: true);
        }
    }
}