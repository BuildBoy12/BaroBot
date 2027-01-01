// -----------------------------------------------------------------------
// <copyright file="LinkCommand.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Commands.SteamCommands;

using System.Text.Json;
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
        bool autoSync = false)
    {
        await DeferAsync(ephemeral: true);
        string? steamId = ulong.TryParse(id, out ulong parsed) ? parsed.ToString() : await ResolveVanityUrlAsync(id);
        if (steamId is null)
        {
            await FollowupAsync("Unable to resolve the provided vanity url. Use your SteamID64 or a correct vanity.", ephemeral: true);
            return;
        }

        var status = await _steamLinkService.LinkAsync(Context.Guild.Id, Context.User.Id, steamId, autoSync);
        await FollowupAsync(status, ephemeral: true);
    }

    /// <summary>
    /// Looks up a custom Steam profile name through the Steam Web API.
    /// </summary>
    /// <param name="vanityName">The custom name from the profile URL.</param>
    /// <returns>A task that returns the SteamID64 or <see langword="null"/> when the API key or resolved ID is missing.</returns>
    private async Task<string?> ResolveVanityUrlAsync(string vanityName)
    {
        if (string.IsNullOrWhiteSpace(_environmentConfig.SteamApiKey))
            return null;

        string url = $"https://api.steampowered.com/ISteamUser/ResolveVanityURL/v1/?key={Uri.EscapeDataString(_environmentConfig.SteamApiKey)}&vanityurl={Uri.EscapeDataString(vanityName)}";
        using HttpResponseMessage response = await Client.GetAsync(url);
        response.EnsureSuccessStatusCode();

        string json = await response.Content.ReadAsStringAsync();
        using JsonDocument doc = JsonDocument.Parse(json);

        JsonElement root = doc.RootElement.GetProperty("response");
        if (root.TryGetProperty("steamid", out JsonElement idElement))
            return idElement.GetString();

        return null;
    }
}
