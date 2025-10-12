// -----------------------------------------------------------------------
// <copyright file="SyncCommand.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Commands.SteamCommands;

using BaroBot.API;
using BaroBot.Database.Domain;
using Discord;
using Discord.Interactions;
using Discord.WebSocket;

public partial class SteamCommand
{
    /// <summary>
    /// Manually resyncs all category roles with owned steam games.
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation.</returns>
    [SlashCommand("sync", "WARNING! This command overrides all current roles and grants roles based off owned games")]
    public async Task Sync()
    {
        try
        {
            SteamLink? existingLink = await _database.FetchOneAsync<SteamLink>(x => x.UserId == Context.User.Id);
            if (existingLink is null)
            {
                await RespondAsync("No steam link found.");
                return;
            }

            var ownedGames = await _steamLinkService.GetOwnedGamesAsync(existingLink);
            if (ownedGames is null)
            {
                ownedGames = existingLink.KnownGames;
                Log.Warn("Using cached owned games to sync due to GetOwnedGamesAsync returning null.");
            }

            List<IRole> toRemove = new();
            List<IRole> toAdd = new();

            SocketGuildUser socketGuildUser = Context.Guild.GetUser(Context.User.Id);

            IEnumerable<Category> categories = await _database.FetchAsync<Category>(x => x.GuildId == Context.Guild.Id);
            foreach (var category in categories)
            {
                if (category.GameId == 0)
                    continue;

                if (ownedGames.Contains(category.GameId))
                    toAdd.Add(Context.Guild.GetRole(category.RoleId));
                else
                    toRemove.Add(Context.Guild.GetRole(category.RoleId));
            }

            await DeferAsync();

            if (toAdd.Count != 0)
                await socketGuildUser.AddRolesAsync(toAdd);

            if (toRemove.Count != 0)
                await socketGuildUser.RemoveRolesAsync(toRemove);

            await FollowupAsync("Successfully synced games.");
        }
        catch (Exception e)
        {
            Log.Error(e);
            await FollowupAsync("Failed to synced games.");
        }
    }
}