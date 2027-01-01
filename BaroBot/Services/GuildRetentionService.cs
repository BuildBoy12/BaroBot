// -----------------------------------------------------------------------
// <copyright file="GuildRetentionService.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Services;

using System.Threading.Channels;
using BaroBot.Database.Domain;
using Discord;
using Discord.Net;
using Discord.WebSocket;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

/// <summary>Reconciles confirmed departures after startup, rejoin and periodic retention checks.</summary>
/// <param name="database">The guild data store.</param>
/// <param name="client">The client whose membership is checked before deletion.</param>
/// <param name="policy">The configured retention grace period.</param>
/// <param name="logger">The host logger for structured operational events.</param>
public sealed class GuildRetentionService(
    DatabaseService database,
    DiscordSocketClient client,
    GuildPolicy policy,
    ILogger<GuildRetentionService> logger) : BackgroundService
{
    private readonly Channel<bool> _signals = Channel.CreateBounded<bool>(1);

    /// <summary>Starts the worker and listens for completed gateway startup and guild joins.</summary>
    /// <param name="cancellationToken">The host startup token.</param>
    /// <returns>A task that completes after subscription.</returns>
    public override async Task StartAsync(CancellationToken cancellationToken)
    {
        await base.StartAsync(cancellationToken);
        client.Ready += SignalAsync;
        client.JoinedGuild += JoinedAsync;
    }

    /// <summary>Detaches gateway callbacks and cancels the worker.</summary>
    /// <param name="cancellationToken">The host shutdown token.</param>
    /// <returns>The shutdown task.</returns>
    public override Task StopAsync(CancellationToken cancellationToken)
    {
        client.Ready -= SignalAsync;
        client.JoinedGuild -= JoinedAsync;
        _signals.Writer.TryComplete();
        return base.StopAsync(cancellationToken);
    }

    /// <summary>Checks for a valid elapsed grace period using UTC ticks.</summary>
    /// <param name="recorded">The stored departure timestamp.</param>
    /// <param name="now">The current UTC timestamp.</param>
    /// <param name="retention">The minimum time to retain the data.</param>
    /// <returns>True when the timestamp is valid and old enough to verify membership.</returns>
    internal static bool Expired(long recorded, long now, TimeSpan retention) =>
        recorded > 0 && now >= recorded && now - recorded >= retention.Ticks;

    /// <summary>Checks an expired departure against Discord before cancelling or consuming the marker.</summary>
    /// <param name="marker">The exact departure recorded for this guild.</param>
    /// <param name="lookup">A fresh guild lookup, which may return null when Discord responds with HTTP 404.</param>
    /// <param name="stillAbsent">Checks that the client is connected and the guild remains absent.</param>
    /// <param name="complete">Consumes the observed marker, optionally purging rows under the membership guard.</param>
    /// <param name="token">Cancels the check before a transaction starts.</param>
    /// <returns>A task that completes after reconciliation or deferral if the guild state changed.</returns>
    internal static async Task ReconcileExpiredAsync(
        GuildDeparture marker,
        Func<Task<IGuild?>> lookup,
        Func<bool> stillAbsent,
        Func<GuildDeparture, bool, Func<bool>, Task> complete,
        CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (!stillAbsent())
            return;

        IGuild? remote;
        try
        {
            remote = await lookup();
        }
        catch (HttpException error) when (error.DiscordCode == DiscordErrorCode.UnknownGuild || (int?)error.DiscordCode == 50001)
        {
            // The documented missing-access response also confirms the bot no longer has access.
            remote = null;
        }

        token.ThrowIfCancellationRequested();
        if (remote is not null)
        {
            if (remote.Id == marker.GuildId)
                await complete(marker, false, () => false);

            return;
        }

        using var lease = await DiscordCreation.EnterGuildAsync(marker.GuildId);
        token.ThrowIfCancellationRequested();
        if (stillAbsent())
            await complete(marker, true, stillAbsent);
    }

    /// <summary>Waits for initial readiness, then reconciles on signals and every hour.</summary>
    /// <param name="stoppingToken">The host shutdown token.</param>
    /// <returns>The task representing the worker lifetime.</returns>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!await _signals.Reader.WaitToReadAsync(stoppingToken))
            return;

        while (!stoppingToken.IsCancellationRequested)
        {
            _signals.Reader.TryRead(out _);
            try
            {
                foreach (var marker in await database.DeparturesAsync(stoppingToken))
                {
                    try
                    {
                        await CheckAsync(marker, stoppingToken);
                    }
                    catch (Exception error) when (!stoppingToken.IsCancellationRequested)
                    {
                        logger.LogWarning(
                            LogDiagnostics.Sanitize(error),
                            "Retaining guild {GuildId} after an inconclusive check ({ErrorType}).",
                            marker.GuildId,
                            error.GetType().Name);
                    }
                }
            }
            catch (Exception error) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogError(
                    LogDiagnostics.Sanitize(error),
                    "Guild retention scan failed ({ErrorType}).",
                    error.GetType().Name);
            }

            using var wake = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
            wake.CancelAfter(TimeSpan.FromHours(1));
            try
            {
                if (!await _signals.Reader.WaitToReadAsync(wake.Token))
                    return;
            }
            catch (OperationCanceledException) when (!stoppingToken.IsCancellationRequested)
            {
                // Run the next scheduled check.
            }
        }
    }

    /// <summary>Requests a new pass so a rejoined guild keeps its data.</summary>
    /// <param name="guild">The guild that added the bot.</param>
    /// <returns>A completed task once the worker has been signaled.</returns>
    private Task JoinedAsync(SocketGuild guild) => SignalAsync();

    /// <summary>Combines overlapping membership checks.</summary>
    /// <returns>A completed task after signaling the worker.</returns>
    private Task SignalAsync()
    {
        _signals.Writer.TryWrite(true);
        return Task.CompletedTask;
    }

    /// <summary>Requires a departure event, elapsed grace period and independent Discord confirmation.</summary>
    /// <param name="marker">The stored departure to reconcile.</param>
    /// <param name="token">The cancellation token for the REST request.</param>
    /// <returns>A task that cancels, defers or completes retention for one guild.</returns>
    private async Task CheckAsync(GuildDeparture marker, CancellationToken token)
    {
        ulong id = marker.GuildId;
        if (client.ConnectionState != ConnectionState.Connected)
            return;

        if (client.GetGuild(id) is { } active)
        {
            if (((IGuild)active).Available)
                await database.CompleteDepartureAsync(marker, false, () => false);

            return;
        }

        if (!Expired(marker.RecordedTicks, DateTime.UtcNow.Ticks, policy.Retention))
            return;

        await ReconcileExpiredAsync(
            marker,
            async () => await client.Rest.GetGuildAsync(id, new RequestOptions { CancelToken = token }),
            () => client.ConnectionState == ConnectionState.Connected && client.GetGuild(id) is null,
            database.CompleteDepartureAsync,
            token);
    }
}
