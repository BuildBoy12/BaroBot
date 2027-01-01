// -----------------------------------------------------------------------
// <copyright file="ImportCommand.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Commands.CategoryCommands;

using BaroBot.API;
using BaroBot.Database.Domain;
using BaroBot.Services;
using Discord;
using Discord.Interactions;
using Discord.WebSocket;

public partial class CategoryCommand
{
    /// <summary>
    /// Imports a preexisting category into the database.
    /// </summary>
    /// <param name="socketCategory">The category to import.</param>
    /// <param name="role">The role to correlate with the category.</param>
    /// <param name="gameId">The Steam app ID associated with the category, or zero for no game.</param>
    /// <param name="selfAssign">Approve a safe, dedicated game role for self-service.</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation.</returns>
    [SlashCommand("import", "Imports a preexisting category")]
    public async Task Import(
        [Summary("category", "The category to import")]
        SocketCategoryChannel socketCategory,
        [Summary("role", "The role to correlate with the category")]
        IRole role,
        [Summary("game-id", "The ID of the steam game this category is associated with")]
        int gameId = 0,
        [Summary("self-assign", "Allow members and Steam sync to assign this game role")]
        bool selfAssign = false)
    {
        await DeferAsync(ephemeral: true);
        if (gameId < 0)
        {
            await FollowupAsync("The Steam game ID cannot be negative.", ephemeral: true);
            return;
        }

        Category imported;
        using (await DiscordCreation.EnterGuildAsync(Context.Guild.Id))
        {
            Category? category = await GetCategory(socketCategory, Context.Guild)
                ?? await GetCategory(socketCategory.Name, Context.Guild);
            if (category != null)
            {
                await FollowupAsync("That category or name is already registered!", ephemeral: true);
                return;
            }

            category = await GetCategory(role, Context.Guild);
            if (category != null)
            {
                await FollowupAsync("That role is already registered!", ephemeral: true);
                return;
            }

            imported = new Category(socketCategory, role, gameId) { SelfAssignable = selfAssign };
            if (Context.User is not SocketGuildUser caller || Context.Guild.GetRole(role.Id) is not { } target ||
                !GameRolePolicy.CanManage(Context.Guild, caller, target) ||
                (selfAssign && GameRolePolicy.Resolve(Context.Guild, imported) is null))
            {
                await FollowupAsync("Choose a manageable role. Self-service requires a dedicated, unprivileged game role.", ephemeral: true);
                return;
            }

            await _database.SaveAsync(imported);
        }

        await NotifySavedAsync(imported, $"Category '{socketCategory.Name}' imported!");
    }
}
