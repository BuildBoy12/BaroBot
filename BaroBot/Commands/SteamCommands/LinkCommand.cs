// -----------------------------------------------------------------------
// <copyright file="LinkCommand.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Commands.SteamCommands;

using System.Text.Json;
using BaroBot.Database.Domain;
using BaroBot.Services;
using Discord.Interactions;

public partial class SteamCommand
{
    /// <summary>
    /// Links a provided SteamID to a discord user.
    /// </summary>
    /// <param name="id">The SteamID64 or CustomURL of the Steam user.</param>
    /// <param name="autoSync">A value indicating whether roles should be automatically added when new categories are created.</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation.</returns>
    [SlashCommand("link", "Creates the link with a given steam id. ")]
    public async Task Link(
        [Summary("id", "A SteamID64 or CustomURL")]
        string id,
        [Summary("auto-sync", "Enables automatic syncing to add roles when categories are created")]
        bool autoSync = true)
    {
        string? steamId = long.TryParse(id, out _) ? id : await ResolveVanityUrlAsync(id);
        if (steamId is null)
        {
            await RespondAsync("Unable to resolve the provided vanity url. Use your SteamID64 or a correct vanity.", ephemeral: true);
            return;
        }

        List<int>? knownGames = await SteamLinkService.GetOwnedGamesAsync(steamId, _environmentConfig.SteamApiKey!);
        if (knownGames is null)
        {
            await RespondAsync("Unable to get owned games. This is likely due to a private profile, invalid ID, or Steam API outage.", ephemeral: true);
            return;
        }

        SteamLink? existingLink = await _database.FetchOneAsync<SteamLink>(x => x.UserId == Context.User.Id);
        if (existingLink is not null)
        {
            existingLink.SteamId = steamId;
            existingLink.KnownGames = knownGames;
            existingLink.UpdateAutomatically = autoSync;
            await _database.UpdateAsync(existingLink);
            await RespondAsync("Successfully updated link!");
            return;
        }

        SteamLink steamLink = new SteamLink(Context.User.Id, steamId, knownGames, autoSync);
        await _database.SaveAsync(steamLink);
        await RespondAsync("Successfully created link!");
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