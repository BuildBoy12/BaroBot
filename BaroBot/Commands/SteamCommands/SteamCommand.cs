// -----------------------------------------------------------------------
// <copyright file="SteamCommand.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Commands.SteamCommands;

using System.Text.Json;
using BaroBot.API;
using BaroBot.Services;
using Discord.Interactions;
using Discord.WebSocket;

/// <summary>
/// Contains commands related to managing steam integration.
/// </summary>
[RequireContext(ContextType.Guild)]
[Group("steam", "Commands related to steam integration")]
public partial class SteamCommand : InteractionModuleBase<SocketInteractionContext>
{
    private static readonly HttpClient Client = new();
    private readonly DatabaseService _database;
    private readonly DiscordSocketClient _client;
    private readonly EnvironmentConfig _environmentConfig;

    /// <summary>
    /// Initializes a new instance of the <see cref="SteamCommand"/> class.
    /// </summary>
    /// <param name="database">An instance of the <see cref="DatabaseService"/> class.</param>
    /// <param name="client">An instance of the <see cref="DiscordSocketClient"/> class.</param>
    /// <param name="environmentConfig">An instance of the <see cref="EnvironmentConfig"/>.</param>
    public SteamCommand(DatabaseService database, DiscordSocketClient client, EnvironmentConfig environmentConfig)
    {
        _database = database;
        _client = client;
        _environmentConfig = environmentConfig;
    }

    private async Task<List<int>?> GetOwnedGamesAsync(string steamId)
    {
        if (string.IsNullOrEmpty(_environmentConfig.SteamApiKey))
        {
            Log.Error("Environment variable for steam api key not set");
            return null;
        }

        try
        {
            string? id = long.TryParse(steamId, out _) ? steamId : await ResolveVanityUrlAsync(steamId);
            if (string.IsNullOrEmpty(id))
            {
                await RespondAsync("Failed to resolve username to a SteamID. It may not exist.", ephemeral: true);
                return null;
            }

            string url =
                $"https://api.steampowered.com/IPlayerService/GetOwnedGames/v1/?" +
                $"key={_environmentConfig.SteamApiKey}&steamid={id}&include_appinfo=true&include_played_free_games=true";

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

    private async Task<string?> ResolveVanityUrlAsync(string vanityName)
    {
        string url = $"https://api.steampowered.com/ISteamUser/ResolveVanityURL/v1/?key={_environmentConfig.SteamApiKey}&vanityurl={vanityName}";
        HttpResponseMessage response = await Client.GetAsync(url);
        response.EnsureSuccessStatusCode();

        string json = await response.Content.ReadAsStringAsync();
        using JsonDocument doc = JsonDocument.Parse(json);

        JsonElement root = doc.RootElement.GetProperty("response");
        if (root.TryGetProperty("steamid", out JsonElement idElement))
            return idElement.GetString();

        return null;
    }
}