// -----------------------------------------------------------------------
// <copyright file="SteamLinkService.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Services;

using System.Text.Json;
using System.Threading.Channels;
using BaroBot.API;
using BaroBot.Database.Domain;
using BaroBot.Events;
using BaroBot.Events.Events;
using Discord.WebSocket;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

/// <summary>
/// Initializes a new instance of the <see cref="SteamLinkService"/> class.
/// </summary>
/// <param name="database">An instance of the <see cref="DatabaseService"/>.</param>
/// <param name="discord">An instance of the <see cref="DiscordSocketClient"/>.</param>
/// <param name="config">An instance of the <see cref="EnvironmentConfig"/>.</param>
/// <param name="dispatcher">An instance of the <see cref="IEventDispatcher"/>.</param>
/// <param name="cache">An instance of the <see cref="IMemoryCache"/>.</param>
/// <param name="logger">The host logger for structured operational events.</param>
public sealed class SteamLinkService(
    DatabaseService database,
    DiscordSocketClient discord,
    EnvironmentConfig config,
    IEventDispatcher dispatcher,
    IMemoryCache cache,
    ILogger<SteamLinkService> logger) : BackgroundService
{
    private static readonly HttpClient Client = new() { Timeout = TimeSpan.FromSeconds(12) };
    private readonly Channel<Guid> _jobs = Channel.CreateBounded<Guid>(128);
    private readonly SemaphoreSlim[] _locks = Enumerable.Range(0, 64).Select(_ => new SemaphoreSlim(1, 1)).ToArray();

    /// <summary>
    /// Starts the Steam grant worker and subscribes to category registrations.
    /// </summary>
    /// <param name="cancellationToken">The token supplied by the host for startup.</param>
    /// <returns>A task that completes when the service has initialized.</returns>
    public override async Task StartAsync(CancellationToken cancellationToken)
    {
        await base.StartAsync(cancellationToken);
        dispatcher.CategoryCreated += ScheduleAsync;
    }

    /// <summary>
    /// Stops scheduling grants and closes the category queue.
    /// </summary>
    /// <param name="cancellationToken">The token supplied by the host for shutdown.</param>
    /// <returns>A task that represents the shutdown operation.</returns>
    public override Task StopAsync(CancellationToken cancellationToken)
    {
        dispatcher.CategoryCreated -= ScheduleAsync;
        _jobs.Writer.TryComplete();
        return base.StopAsync(cancellationToken);
    }

    /// <summary>
    /// Determines whether the cached collection of owned Steam games is valid and has not expired.
    /// </summary>
    /// <param name="link">The Steam link whose cached games should be evaluated.</param>
    /// <param name="now">The current UTC time expressed in ticks.</param>
    /// <returns>
    /// <see langword="true"/> if the cached collection is nonempty, contains only unique positive game IDs,
    /// and was successfully refreshed within the previous 15 minutes, or <see langword="false"/> otherwise.
    /// </returns>
    internal static bool Fresh(SteamLink link, long now) =>
        link.KnownGames is { Count: > 0 } known && known.All(id => id > 0) &&
        known.Distinct().Count() == known.Count && link.LastQueried > 0 && link.LastQueried <= now &&
        now - link.LastQueried < TimeSpan.FromMinutes(15).Ticks;

    /// <summary>
    /// Validates a collection of owned Steam games and updates the associated Steam link upon successful validation.
    /// </summary>
    /// <param name="link">The Steam link whose cached games and query timestamp should be updated.</param>
    /// <param name="games">The collection of game IDs retrieved from Steam.</param>
    /// <param name="timestamp">The UTC time of the refresh expressed in ticks.</param>
    /// <returns>
    /// <see langword="true"/> if the collection is nonempty, contains only unique positive game IDs,
    /// and was accepted, or <see langword="false"/> otherwise.
    /// </returns>
    /// <remarks>
    /// An unsuccessful refresh preserves the previously cached games and query timestamp.
    /// Changes to the Steam link are made in memory and must be persisted separately.
    /// </remarks>
    internal static bool AcceptRefresh(SteamLink link, List<int>? games, long timestamp)
    {
        if (games is not { Count: > 0 } || games.Any(id => id <= 0) || games.Distinct().Count() != games.Count)
            return false;

        link.KnownGames = games;
        link.LastQueried = timestamp;
        return true;
    }

    /// <summary>
    /// Parses and validates the collection of owned game IDs returned by the Steam Web API.
    /// </summary>
    /// <param name="root">The root JSON element of the Steam API response.</param>
    /// <returns>
    /// A collection of unique positive game IDs, or <see langword="null"/> if the response is malformed,
    /// the collection is empty, contains invalid or duplicate IDs, or does not match the reported game count.
    /// </returns>
    internal static List<int>? ParseGames(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("response", out var response) || response.ValueKind != JsonValueKind.Object ||
            !response.TryGetProperty("games", out var games) || games.ValueKind != JsonValueKind.Array ||
            games.GetArrayLength() == 0 || !response.TryGetProperty("game_count", out var count) ||
            count.ValueKind != JsonValueKind.Number || !count.TryGetInt32(out int reported) || reported != games.GetArrayLength())
            return null;

        List<int> ids = new(reported);
        foreach (var game in games.EnumerateArray())
        {
            if (game.ValueKind != JsonValueKind.Object || !game.TryGetProperty("appid", out var id) ||
                id.ValueKind != JsonValueKind.Number || !id.TryGetInt32(out int appId) || appId <= 0)
                return null;

            ids.Add(appId);
        }

        return ids.Distinct().Count() == reported ? ids : null;
    }

    /// <summary>
    /// Creates or updates the association between a Discord user and a Steam profile within the specified guild.
    /// </summary>
    /// <param name="guildId">The ID of the guild in which to establish the association.</param>
    /// <param name="userId">The ID of the Discord user linking their Steam profile.</param>
    /// <param name="steamId">The SteamID64 of the Steam profile to associate with the user.</param>
    /// <param name="autoSync">Whether eligible game roles should be automatically assigned when new categories are created.</param>
    /// <returns>
    /// A <see cref="Task{TResult}"/> whose result contains a user-facing message describing the outcome of the operation.
    /// </returns>
    /// <remarks>
    /// An existing association remains unchanged if a valid, nonempty collection of owned games cannot be retrieved.
    /// </remarks>
    internal Task<string> LinkAsync(ulong guildId, ulong userId, string steamId, bool autoSync) =>
        WithLinkAsync(
            guildId,
            userId,
            async existing =>
            {
                var games = await DownloadAsync(steamId, CancellationToken.None);
                if (games is null)
                    return "I couldn't verify a nonempty game list. Your previous link is unchanged.";

                var link = existing ?? new SteamLink { GuildId = guildId, UserId = userId };
                link.SteamId = steamId;
                link.UpdateAutomatically = autoSync;
                link.KnownGames = games;
                link.LastQueried = DateTime.UtcNow.Ticks;
                if (existing is null)
                    await database.SaveAsync(link);
                else
                    await database.UpdateAsync(link);

                return autoSync ? "Linked in this server with automatic game roles enabled." : "Linked in this server. Automatic game roles are off.";
            },
            CancellationToken.None);

    /// <summary>
    /// Toggles automatic game role assignment for a user's Steam link within the specified guild.
    /// </summary>
    /// <param name="guildId">The ID of the guild in which to toggle automatic role assignment.</param>
    /// <param name="userId">The ID of the Discord user whose preference should be updated.</param>
    /// <returns>
    /// A <see cref="Task{TResult}"/> whose result contains a user-facing message indicating the updated
    /// preference or that no Steam profile is linked within the specified guild.
    /// </returns>
    internal Task<string> ToggleAsync(ulong guildId, ulong userId) =>
        WithLinkAsync(
            guildId,
            userId,
            async link =>
            {
                if (link is null)
                    return "Link your Steam profile in this server first.";

                link.UpdateAutomatically = !link.UpdateAutomatically;
                await database.UpdateAsync(link);
                return link.UpdateAutomatically ? "Automatic game roles enabled here." : "Automatic game roles disabled here.";
            },
            CancellationToken.None);

    /// <summary>Erases the caller’s Steam link, cached games and automatic grant preference in one guild.</summary>
    /// <param name="guildId">The guild where the command was invoked.</param>
    /// <param name="userId">The Discord member requesting removal.</param>
    /// <returns>A task returning the unlink result without altering existing Discord roles.</returns>
    internal Task<string> UnlinkAsync(ulong guildId, ulong userId) =>
        WithLinkAsync(
            guildId,
            userId,
            async link =>
            {
                if (link is null)
                    return "No Steam profile is linked in this server.";

                await database.DeleteAsync(link);
                return "Removed your link, saved games and automatic grants here. Existing roles were kept.";
            },
            CancellationToken.None);

    /// <summary>
    /// Synchronizes a guild member's eligible game roles with the games owned by their linked Steam profile.
    /// </summary>
    /// <param name="member">The guild member whose game roles should be synchronized.</param>
    /// <returns>
    /// A <see cref="Task{TResult}"/> whose result contains a user-facing message indicating the number
    /// of roles updated or the reason synchronization could not be performed.
    /// </returns>
    /// <remarks>
    /// Only roles approved by <see cref="GameRolePolicy"/> are added or removed.
    /// Existing roles remain unchanged if a valid collection of owned games cannot be obtained.
    /// </remarks>
    internal Task<string> SyncAsync(SocketGuildUser member) =>
        WithLinkAsync(
            member.Guild.Id,
            member.Id,
            async link =>
            {
                if (link is null)
                    return "Link your Steam profile in this server first.";

                var games = await RefreshAsync(link, CancellationToken.None);
                if (games is null)
                    return "Steam didn't return a usable game list. No roles were changed.";

                var categories = await database.FetchAsync<Category>(c => c.GuildId == member.Guild.Id && c.GameId > 0);
                var owned = games.ToHashSet();
                int changed = 0;
                foreach (var category in categories)
                {
                    var role = GameRolePolicy.Resolve(member.Guild, category);
                    if (role is null)
                        continue;

                    bool has = member.Roles.Any(r => r.Id == role.Id);
                    bool wants = owned.Contains(category.GameId);
                    if (has == wants)
                        continue;
                    if (wants)
                        await member.AddRoleAsync(role);
                    else
                        await member.RemoveRoleAsync(role);

                    changed++;
                }

                return $"Updated {changed} approved game roles.";
            },
            CancellationToken.None);

    /// <summary>
    /// Processes approved game categories for members who opted into automatic role assignment.
    /// </summary>
    /// <param name="stoppingToken">The token signaled when the host requests shutdown.</param>
    /// <returns>A task that represents the lifetime of the background service.</returns>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var id in _jobs.Reader.ReadAllAsync(stoppingToken))
        {
            try
            {
                var category = await database.FetchOneAsync<Category>(c => c.Id == id);
                if (category is null || discord.GetGuild(category.GuildId) is not { } guild || !((Discord.IGuild)guild).Available)
                    continue;

                if (category.PendingAction is not null || !category.SelfAssignable || category.GameId <= 0)
                    continue;

                var users = await database.AutomaticSteamUsersAsync(guild.Id, stoppingToken);
                if (users.Count == 0)
                    continue;

                if (!guild.HasAllMembers && users.Any(idToCheck => guild.GetUser(idToCheck) is null))
                    await guild.DownloadUsersAsync().WaitAsync(TimeSpan.FromSeconds(60), stoppingToken);

                foreach (var userId in users)
                {
                    stoppingToken.ThrowIfCancellationRequested();
                    if (guild.GetUser(userId) is not { IsBot: false } user)
                        continue;

                    try
                    {
                        await WithLinkAsync(
                            guild.Id,
                            user.Id,
                            async link =>
                            {
                                if (link is null || !link.UpdateAutomatically)
                                    return false;

                                var games = await RefreshAsync(link, stoppingToken);
                                if (games is null || !games.Contains(category.GameId))
                                    return false;

                                var current = await database.FetchOneAsync<Category>(c => c.Id == id && c.GuildId == guild.Id);
                                if (current is null || current.GameId != category.GameId ||
                                    GameRolePolicy.Resolve(guild, current) is not { } role || user.Roles.Any(r => r.Id == role.Id))
                                    return false;

                                await user.AddRoleAsync(role);
                                return true;
                            },
                            stoppingToken);
                    }
                    catch (Exception e) when (!stoppingToken.IsCancellationRequested)
                    {
                        logger.LogWarning(
                            LogDiagnostics.Sanitize(e),
                            "Steam grant failed in {GuildId} for {UserId} ({ErrorType}).",
                            guild.Id,
                            user.Id,
                            e.GetType().Name);
                    }

                    await Task.Delay(250, stoppingToken);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception error)
            {
                logger.LogError(
                    LogDiagnostics.Sanitize(error),
                    "Steam category job {CategoryId} failed ({ErrorType}).",
                    id,
                    error.GetType().Name);
            }
        }
    }

    /// <summary>
    /// Serializes operations on a member’s guild-specific Steam link from lookup through completion.
    /// </summary>
    /// <typeparam name="T">The result type of the operation.</typeparam>
    /// <param name="guildId">The ID of the guild where the link is stored.</param>
    /// <param name="userId">The Discord ID of the linked member.</param>
    /// <param name="action">The operation to invoke with the latest link or <see langword="null"/> if none exists.</param>
    /// <param name="token">The token that cancels the wait for the link lock.</param>
    /// <returns>A task that returns the result of the supplied operation.</returns>
    /// <remarks>The lock prevents a refresh from overwriting a newer link or preference change.</remarks>
    private async Task<T> WithLinkAsync<T>(ulong guildId, ulong userId, Func<SteamLink?, Task<T>> action, CancellationToken token)
    {
        var gate = _locks[(int)((guildId ^ userId) % (ulong)_locks.Length)];
        await gate.WaitAsync(token);
        try
        {
            var link = await database.FetchOneAsync<SteamLink>(x => x.GuildId == guildId && x.UserId == userId);
            return await action(link);
        }
        finally
        {
            gate.Release();
        }
    }

    /// <summary>
    /// Reuses a fresh game list or persists a validated replacement from Steam.
    /// </summary>
    /// <param name="link">The link whose game snapshot to refresh.</param>
    /// <param name="token">The token that cancels the operation.</param>
    /// <returns>
    /// A task that returns the current game IDs or <see langword="null"/> if Steam supplied no usable replacement.
    /// </returns>
    private async Task<List<int>?> RefreshAsync(SteamLink link, CancellationToken token)
    {
        if (Fresh(link, DateTime.UtcNow.Ticks))
            return link.KnownGames;

        var result = await DownloadAsync(link.SteamId, token);
        if (!AcceptRefresh(link, result, DateTime.UtcNow.Ticks))
            return null;

        await database.UpdateAsync(link);
        return result;
    }

    /// <summary>
    /// Requests and validates owned games, temporarily backing off after an unsuccessful lookup.
    /// </summary>
    /// <param name="steamId">The numeric SteamID64 of the profile.</param>
    /// <param name="token">The token that cancels the operation.</param>
    /// <returns>
    /// A task that returns a nonempty list of unique app IDs or <see langword="null"/> if the request was skipped or
    /// unsuccessful.
    /// </returns>
    private async Task<List<int>?> DownloadAsync(string steamId, CancellationToken token)
    {
        string key = $"steam-backoff:{steamId}";
        if (cache.TryGetValue(key, out _) || string.IsNullOrWhiteSpace(config.SteamApiKey) ||
            !ulong.TryParse(steamId, out ulong id))
            return null;

        try
        {
            string url = "https://api.steampowered.com/IPlayerService/GetOwnedGames/v1/" +
                $"?key={Uri.EscapeDataString(config.SteamApiKey)}&steamid={id}&include_played_free_games=true";
            using var response = await Client.GetAsync(url, token);
            response.EnsureSuccessStatusCode();
            using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(token));
            var ids = ParseGames(doc.RootElement);
            if (ids is not null)
                return ids;
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception error)
        {
            logger.LogWarning(
                LogDiagnostics.Sanitize(error),
                "Steam lookup failed ({ErrorType}).",
                error.GetType().Name);
        }

        cache.Set(key, true, TimeSpan.FromSeconds(30));
        return null;
    }

    /// <summary>
    /// Queues an automatic grant check for a saved, self-assignable game category.
    /// </summary>
    /// <param name="ev">The event carrying the saved category.</param>
    /// <returns>A completed task after submitting the category ID or skipping an ineligible category.</returns>
    /// <exception cref="InvalidOperationException">The Steam grant queue is full or closed.</exception>
    private Task ScheduleAsync(CategoryCreatedEvent ev)
    {
        if (ev.Category.GameId <= 0 || !ev.Category.SelfAssignable)
            return Task.CompletedTask;

        if (!_jobs.Writer.TryWrite(ev.Category.Id))
            throw new InvalidOperationException("Automatic Steam grant queue unavailable.");

        return Task.CompletedTask;
    }
}
