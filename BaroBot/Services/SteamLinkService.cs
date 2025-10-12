// -----------------------------------------------------------------------
// <copyright file="SteamLinkService.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Services;

using System.Collections.Concurrent;
using System.Text.Json;
using BaroBot.API;
using BaroBot.Database.Domain;
using BaroBot.Events;
using BaroBot.Events.Events;
using Discord.WebSocket;
using Microsoft.Extensions.Hosting;

/// <summary>
/// Handles assigning users to category roles when a category is created and runs periodic checks on users to see if they acquired a game.
/// </summary>
public class SteamLinkService : IHostedService
{
    private static readonly HttpClient Client = new();
    private static readonly ConcurrentDictionary<string, DateTime> SteamRateCache = new();
    private readonly DatabaseService _database;
    private readonly DiscordSocketClient _discord;
    private readonly EnvironmentConfig _environmentConfig;
    private readonly IEventDispatcher _dispatcher;

    /// <summary>
    /// Initializes a new instance of the <see cref="SteamLinkService"/> class.
    /// </summary>
    /// <param name="database">An instance of the <see cref="DatabaseService"/>.</param>
    /// <param name="discord">An instance of the <see cref="DiscordSocketClient"/>.</param>
    /// <param name="environmentConfig">An instance of the <see cref="EnvironmentConfig"/>.</param>
    /// <param name="dispatcher">An instance of the <see cref="IEventDispatcher"/>.</param>
    public SteamLinkService(DatabaseService database, DiscordSocketClient discord, EnvironmentConfig environmentConfig, IEventDispatcher dispatcher)
    {
        _database = database;
        _discord = discord;
        _environmentConfig = environmentConfig;
        _dispatcher = dispatcher;
    }

    /// <summary>
    /// Gets all games owned by a steam user as well as enforces and sets a rate limit on a steam link.
    /// </summary>
    /// <param name="steamLink">The <see cref="SteamLink"/> to get the games for.</param>
    /// <returns>A list of game ids.</returns>
    public async Task<List<int>?> GetOwnedGamesAsync(SteamLink steamLink)
    {
        try
        {
            if (RateLimit(steamLink))
                return steamLink.KnownGames;

            List<int>? ownedGames = await GetOwnedGamesAsync(steamLink.SteamId);
            steamLink.LastQueried = DateTime.UtcNow.Ticks;
            await _database.UpdateAsync(steamLink);
            return ownedGames;
        }
        catch (Exception e)
        {
            Log.Error("Error while grabbing owned games: " + e);
            return null;
        }
    }

    /// <summary>
    /// Gets all games owned by a steam user.
    /// </summary>
    /// <param name="steamId">The steam id to get the games for.</param>
    /// <returns>A list of game ids.</returns>
    public async Task<List<int>?> GetOwnedGamesAsync(string steamId)
    {
        if (string.IsNullOrEmpty(steamId) || string.IsNullOrEmpty(_environmentConfig.SteamApiKey))
            return null;

        try
        {
            string url =
                $"https://api.steampowered.com/IPlayerService/GetOwnedGames/v1/?" +
                $"key={_environmentConfig.SteamApiKey}&steamid={steamId}&include_appinfo=true&include_played_free_games=true";

            HttpResponseMessage response = await Client.GetAsync(url);
            response.EnsureSuccessStatusCode();

            string json = await response.Content.ReadAsStringAsync();

            using JsonDocument doc = JsonDocument.Parse(json);
            JsonElement root = doc.RootElement;

            if (!root.TryGetProperty("response", out JsonElement responseElem))
            {
                Log.Error("Unexpected API response.");
                return null;
            }

            if (!responseElem.TryGetProperty("games", out JsonElement games))
            {
                Log.Error("No games found (the profile may be private).");
                return null;
            }

            List<int> appIds = new List<int>();
            foreach (JsonElement game in games.EnumerateArray())
            {
                if (game.TryGetProperty("appid", out JsonElement appid))
                {
                    appIds.Add(appid.GetInt32());
                }
            }

            return appIds;
        }
        catch (Exception e)
        {
            Log.Error("Error while grabbing owned games: " + e);
        }

        return null;
    }

    /// <inheritdoc />
    public Task StartAsync(CancellationToken cancellationToken)
    {
        _dispatcher.CategoryCreated += OnCategoryCreated;
        Log.Info("Started Steam Link Service");
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task StopAsync(CancellationToken cancellationToken)
    {
        _dispatcher.CategoryCreated -= OnCategoryCreated;
        return Task.CompletedTask;
    }

    private static bool RateLimit(SteamLink steamLink)
    {
        if (string.IsNullOrEmpty(steamLink.SteamId))
            return false;

        if (SteamRateCache.TryGetValue(steamLink.SteamId, out var cacheTime) &&
            (DateTime.UtcNow - cacheTime) < TimeSpan.FromMinutes(15))
            return true;

        if (steamLink.LastQueried != 0)
        {
            DateTime lastDbTime = new DateTime(steamLink.LastQueried, DateTimeKind.Utc);
            if ((DateTime.UtcNow - lastDbTime) < TimeSpan.FromMinutes(15))
            {
                SteamRateCache[steamLink.SteamId] = DateTime.UtcNow;
                return true;
            }
        }

        SteamRateCache[steamLink.SteamId] = DateTime.UtcNow;
        return false;
    }

    private async Task OnCategoryCreated(CategoryCreatedEvent ev)
    {
        if (ev.Category.GameId == 0)
            return;

        var guild = _discord.GetGuild(ev.Category.GuildId);
        await guild.DownloadUsersAsync();
        foreach (var user in guild.Users)
        {
            try
            {
                SteamLink? steamLink = await _database.FetchOneAsync<SteamLink>(x => x.UserId == user.Id);
                if (steamLink is null || !steamLink.UpdateAutomatically)
                    continue;

                await Task.Delay(Random.Shared.Next(100, 500));
                List<int>? ownedGames = await GetOwnedGamesAsync(steamLink);
                if (ownedGames is null)
                    continue;

                if (ownedGames.Contains(ev.Category.GameId))
                    await user.AddRoleAsync(ev.Category.RoleId);
            }
            catch (Exception e)
            {
                Log.Error("[OnCategoryCreated] Error during Steam link update for user " + user.Username + "\n" + e);
            }
        }
    }
}