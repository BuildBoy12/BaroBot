// -----------------------------------------------------------------------
// <copyright file="SteamLinkService.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Services;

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
    /// Gets all games owned by a steam user.
    /// </summary>
    /// <param name="steamId">The SteamID64 or Custom URL to check.</param>
    /// <param name="apiKey">The Steam API key.</param>
    /// <returns>A list of game ids.</returns>
    public static async Task<List<int>?> GetOwnedGamesAsync(string steamId, string apiKey)
    {
        if (string.IsNullOrEmpty(apiKey))
            return null;

        try
        {
            string? id = long.TryParse(steamId, out _) ? steamId : await ResolveVanityUrlAsync(steamId, apiKey);
            if (string.IsNullOrEmpty(id))
                return null;

            string url =
                $"https://api.steampowered.com/IPlayerService/GetOwnedGames/v1/?" +
                $"key={apiKey}&steamid={id}&include_appinfo=true&include_played_free_games=true";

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

    private static async Task<string?> ResolveVanityUrlAsync(string vanityName, string apiKey)
    {
        string url = $"https://api.steampowered.com/ISteamUser/ResolveVanityURL/v1/?key={apiKey}&vanityurl={vanityName}";
        HttpResponseMessage response = await Client.GetAsync(url);
        response.EnsureSuccessStatusCode();

        string json = await response.Content.ReadAsStringAsync();
        using JsonDocument doc = JsonDocument.Parse(json);

        JsonElement root = doc.RootElement.GetProperty("response");
        if (root.TryGetProperty("steamid", out JsonElement idElement))
            return idElement.GetString();

        return null;
    }

    private async Task OnCategoryCreated(CategoryCreatedEvent ev)
    {
        Log.Warn(nameof(OnCategoryCreated));
        if (ev.Category.GameId == 0)
            return;

        var guild = _discord.GetGuild(ev.Category.GuildId);
        foreach (var user in guild.Users)
        {
            try
            {
                Log.Warn(user.DisplayName);
                SteamLink? steamLink = await _database.FetchOneAsync<SteamLink>(x => x.UserId == user.Id);
                if (steamLink is null || !steamLink.UpdateAutomatically)
                    continue;

                Log.Info(user.DisplayName);
                List<int>? ownedGames = await GetOwnedGamesAsync(steamLink.SteamId, _environmentConfig.SteamApiKey!);
                if (ownedGames is not null && ownedGames.Contains(ev.Category.GameId))
                {
                    await user.AddRoleAsync(ev.Category.RoleId);
                    Log.Info(1);
                }
            }
            catch (Exception e)
            {
                Log.Error("[OnCategoryCreated] Error during Steam link update for user " + user.Username + "\n" + e);
            }
        }
    }
}