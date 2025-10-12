// -----------------------------------------------------------------------
// <copyright file="SteamIdCommand.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Commands.CategoryCommands;

using BaroBot.API;
using BaroBot.Database.Domain;
using BaroBot.Services;
using Discord.Interactions;
using Discord.WebSocket;

public partial class CategoryCommand
{
    /// <summary>
    /// Edits a category's steam game id.
    /// </summary>
    /// <param name="socketCategory">The category to edit.</param>
    /// <param name="gameId">The new id.</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation.</returns>
    [SlashCommand("gameid", "Updates a category's steam game id.")]
    public async Task GameId(
        [Summary("category", "The category to edit")]
        SocketCategoryChannel socketCategory,
        [Summary("game-id", "The new id")]
        int gameId)
    {
        Category? category = await GetCategory(socketCategory, Context.Guild);
        if (category is null)
        {
            await RespondAsync("That category is not registered!");
            return;
        }

        category.GameId = gameId;
        await _database.UpdateAsync(category);

        foreach (var user in Context.Guild.Users)
        {
            try
            {
                SteamLink? steamLink = await _database.FetchOneAsync<SteamLink>(x => x.UserId == user.Id);
                if (steamLink is null || !steamLink.UpdateAutomatically)
                    continue;

                List<int>? ownedGames = await SteamLinkService.GetOwnedGamesAsync(steamLink.SteamId, _environmentConfig.SteamApiKey!);
                if (ownedGames is not null && ownedGames.Contains(category.GameId))
                    await user.AddRoleAsync(category.RoleId);
            }
            catch (Exception e)
            {
                Log.Error("[OnCategoryCreated] Error during Steam link update for user " + user.Username + "\n" + e);
            }
        }

        await RespondAsync($"Category {category.Name}'s game id is now {category.GameId}");
    }
}