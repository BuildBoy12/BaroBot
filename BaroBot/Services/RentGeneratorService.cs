// -----------------------------------------------------------------------
// <copyright file="RentGeneratorService.cs" company="Build">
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

/// <summary>
/// Creates temporary voice rooms for generator users and reconciles rental records after reconnects.
/// </summary>
/// <param name="database">The service that stores voice generators, room registrations and guild preferences.</param>
/// <param name="client">The Discord client that provides voice and guild events.</param>
/// <param name="policy">The room management and creation cooldown settings.</param>
/// <param name="logger">The host logger for structured operational events.</param>
public sealed class RentGeneratorService(
    DatabaseService database,
    DiscordSocketClient client,
    GuildPolicy policy,
    ILogger<RentGeneratorService> logger) : BackgroundService
{
    private readonly RentalCooldown _cooldown = new();
    private readonly Channel<VoiceChange>[] _changes = Enumerable.Range(0, 8)
        .Select(_ => Channel.CreateBounded<VoiceChange>(256)).ToArray();

    private readonly Channel<FailedRoom> _failedRooms = Channel.CreateBounded<FailedRoom>(128);
    private readonly Channel<bool> _ready = Channel.CreateBounded<bool>(1);
    private readonly SemaphoreSlim[] _gates = Enumerable.Range(0, 32).Select(_ => new SemaphoreSlim(1, 1)).ToArray();

    /// <summary>
    /// Starts the rental workers and subscribes to gateway and voice events.
    /// </summary>
    /// <param name="cancellationToken">The token supplied by the host for startup.</param>
    /// <returns>A task that completes when the service has initialized.</returns>
    public override async Task StartAsync(CancellationToken cancellationToken)
    {
        await base.StartAsync(cancellationToken);
        client.Ready += OnReady;
        client.GuildAvailable += OnGuildAvailable;
        client.UserVoiceStateUpdated += OnUserVoiceStateUpdated;
        client.ChannelDestroyed += OnChannelDestroyed;
    }

    /// <summary>
    /// Unsubscribes from voice and gateway events and closes the cleanup queues.
    /// </summary>
    /// <param name="cancellationToken">The token supplied by the host for shutdown.</param>
    /// <returns>A task that represents the shutdown operation.</returns>
    public override Task StopAsync(CancellationToken cancellationToken)
    {
        client.Ready -= OnReady;
        client.GuildAvailable -= OnGuildAvailable;
        client.UserVoiceStateUpdated -= OnUserVoiceStateUpdated;
        client.ChannelDestroyed -= OnChannelDestroyed;
        foreach (var queue in _changes)
            queue.Writer.TryComplete();

        _ready.Writer.TryComplete();
        _failedRooms.Writer.TryComplete();
        return base.StopAsync(cancellationToken);
    }

    /// <summary>
    /// Determines whether a user has joined, left, or switched voice channels.
    /// </summary>
    /// <param name="oldId">The ID of the previous voice channel, or <see langword="null"/> if disconnected.</param>
    /// <param name="newId">The ID of the current voice channel, or <see langword="null"/> if disconnected.</param>
    /// <returns>
    /// <see langword="true"/> if the voice channel has changed, or <see langword="false"/> otherwise.
    /// </returns>
    internal static bool ChangedChannel(ulong? oldId, ulong? newId) => oldId != newId;

    /// <summary>Forgets a missing registration only after Discord confirms its absence.</summary>
    /// <param name="lookup">The fresh REST channel lookup, which may return null on HTTP 404.</param>
    /// <param name="stillMissing">Checks the connection, guild availability and socket cache again.</param>
    /// <param name="forget">Removes both kinds of voice registration in the original guild.</param>
    /// <param name="token">Cancels cleanup when the worker stops.</param>
    /// <returns>A task that completes after checking the channel and applying any necessary cleanup.</returns>
    internal static async Task ReconcileMissingAsync(
        Func<Task<IChannel?>> lookup,
        Func<bool> stillMissing,
        Func<Task> forget,
        CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        try
        {
            if (await lookup() is not null)
                return;
        }
        catch (HttpException error) when (error.DiscordCode == DiscordErrorCode.UnknownChannel)
        {
            // Some Discord.Net paths throw for a missing channel while others return null.
        }

        token.ThrowIfCancellationRequested();
        if (stillMissing())
            await forget();
    }

    /// <summary>
    /// Runs guild reconciliation and failed rental cleanup concurrently.
    /// </summary>
    /// <param name="stoppingToken">The token signaled when the host requests shutdown.</param>
    /// <returns>A task that represents the lifetime of the background service.</returns>
    protected override Task ExecuteAsync(CancellationToken stoppingToken) =>
        Task.WhenAll(_changes.Select(queue => ProcessChangesAsync(queue.Reader, stoppingToken))
            .Append(ReconcileGuildsAsync(stoppingToken))
            .Append(CleanupFailuresAsync(stoppingToken)));

    /// <summary>
    /// Checks stored generators and rentals after a ready or guild availability notification.
    /// </summary>
    /// <param name="stoppingToken">The token signaled when the host requests shutdown.</param>
    /// <returns>A task that processes reconciliation signals until shutdown.</returns>
    private async Task ReconcileGuildsAsync(CancellationToken stoppingToken)
    {
        await foreach (var signal in _ready.Reader.ReadAllAsync(stoppingToken))
        {
            await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
            try
            {
                foreach (var row in await database.FetchAsync<RentGenerator>())
                    await ReconcileAsync(row.GuildId, row.ChannelId, false, stoppingToken);
                foreach (var row in await database.FetchAsync<RentedChannel>())
                    await ReconcileAsync(row.GuildId, row.ChannelId, true, stoppingToken);
            }
            catch (Exception e) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogError(
                    LogDiagnostics.Sanitize(e),
                    "Voice reconciliation failed ({ErrorType}).",
                    e.GetType().Name);
            }
        }
    }

    /// <summary>
    /// Requests reconciliation when Discord makes a guild available.
    /// </summary>
    /// <param name="guild">The guild that became available.</param>
    /// <returns>A completed task once reconciliation has been requested.</returns>
    private Task OnGuildAvailable(SocketGuild guild) => OnReady();

    /// <summary>
    /// Requests a reconciliation pass, combining multiple pending notifications.
    /// </summary>
    /// <returns>A completed task after signaling the worker.</returns>
    private Task OnReady()
    {
        // Multiple ready notifications only need one reconciliation pass.
        _ready.Writer.TryWrite(true);
        return Task.CompletedTask;
    }

    /// <summary>
    /// Checks one registration and removes empty rentals or records for channels Discord confirms are gone.
    /// </summary>
    /// <param name="guildId">The ID of the guild that owns the channel.</param>
    /// <param name="channelId">The ID of the channel to process.</param>
    /// <param name="rental"><see langword="true"/> for a rented room or <see langword="false"/> for a generator.</param>
    /// <param name="token">The token that cancels the operation.</param>
    /// <returns>A task that completes after checking or deferring the registration.</returns>
    private async Task ReconcileAsync(ulong guildId, ulong channelId, bool rental, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (client.GetGuild(guildId) is not { IsSynced: true } guild || !((IGuild)guild).Available)
            return;

        try
        {
            if (guild.GetChannel(channelId) is SocketVoiceChannel voice)
            {
                if (rental)
                    await RemoveEmptyAsync(voice);
                return;
            }

            // Missing from the socket cache is inconclusive. Keep the record unless
            // Discord confirms the channel is gone or sends ChannelDestroyed.
            await ReconcileMissingAsync(
                async () => await client.Rest.GetChannelAsync(channelId, new RequestOptions { CancelToken = token }),
                () => client.ConnectionState == ConnectionState.Connected &&
                    client.GetGuild(guildId) is { IsSynced: true } current &&
                    ((IGuild)current).Available && current.GetChannel(channelId) is null,
                () => database.ForgetVoiceChannelAsync(guildId, channelId),
                token);
        }
        catch (Exception e) when (!token.IsCancellationRequested)
        {
            logger.LogWarning(
                LogDiagnostics.Sanitize(e),
                "Skipped voice cleanup for {ChannelId} ({ErrorType}).",
                channelId,
                e.GetType().Name);
        }
    }

    /// <summary>Captures voice transitions in a FIFO queue selected by member ID.</summary>
    /// <param name="user">The user whose state changed.</param>
    /// <param name="before">The state before the event.</param>
    /// <param name="after">The state after the event.</param>
    /// <returns>A completed task without waiting for REST or MySQL.</returns>
    private Task OnUserVoiceStateUpdated(SocketUser user, SocketVoiceState before, SocketVoiceState after)
    {
        var previous = before.VoiceChannel;
        var next = after.VoiceChannel;
        if (!ChangedChannel(previous?.Id, next?.Id) || (next ?? previous) is not { } channel)
            return Task.CompletedTask;

        return QueueChange(new VoiceChange(channel.Guild.Id, user.Id, previous?.Id, user.IsBot ? null : next?.Id, null));
    }

    /// <summary>Schedules database cleanup for a deleted voice channel.</summary>
    /// <param name="channel">The destroyed channel.</param>
    /// <returns>A completed task after enqueueing the deletion.</returns>
    private Task OnChannelDestroyed(SocketChannel channel) =>
        channel is SocketVoiceChannel voice
            ? QueueChange(new VoiceChange(voice.Guild.Id, 0, null, null, voice.Id))
            : Task.CompletedTask;

    /// <summary>Attempts admission without blocking the gateway. Overflow signals reconciliation.</summary>
    /// <param name="change">The captured identifiers to process.</param>
    /// <returns>A completed task after scheduling or reporting the missed change.</returns>
    private Task QueueChange(VoiceChange change)
    {
        int index = (int)((change.Destroyed ?? change.MemberId) % (ulong)_changes.Length);
        if (!_changes[index].Writer.TryWrite(change))
        {
            logger.LogWarning("Voice queue full in guild {GuildId}. Scheduling reconciliation.", change.GuildId);
            return OnReady();
        }

        return Task.CompletedTask;
    }

    /// <summary>Processes one ordered queue, rechecking membership before creating a room.</summary>
    /// <param name="reader">The queue assigned to this worker.</param>
    /// <param name="token">The host shutdown token.</param>
    /// <returns>The task representing the worker lifetime.</returns>
    private async Task ProcessChangesAsync(ChannelReader<VoiceChange> reader, CancellationToken token)
    {
        await foreach (var change in reader.ReadAllAsync(token))
        {
            try
            {
                if (change.Destroyed is ulong gone)
                {
                    await database.ForgetVoiceChannelAsync(change.GuildId, gone);
                    continue;
                }

                if (client.GetGuild(change.GuildId) is not { } guild || !((IGuild)guild).Available)
                    continue;

                if (change.Previous is ulong old && guild.GetVoiceChannel(old) is { } previous)
                {
                    try
                    {
                        await RemoveEmptyAsync(previous);
                    }
                    catch (Exception error) when (!token.IsCancellationRequested)
                    {
                        logger.LogWarning(
                            LogDiagnostics.Sanitize(error),
                            "Room cleanup failed for {ChannelId} ({ErrorType}).",
                            old,
                            error.GetType().Name);
                        await OnReady();
                    }
                }

                if (change.Next is not ulong id || guild.GetVoiceChannel(id) is not { } next)
                    continue;

                var generator = await database.FetchOneAsync<RentGenerator>(g => g.GuildId == guild.Id && g.ChannelId == id);
                if (generator is not null && guild.GetUser(change.MemberId) is { IsBot: false } member &&
                    member.VoiceChannel?.Id == id && _cooldown.TryBegin(guild.Id, member.Id, Environment.TickCount64, policy.Cooldown))
                    await GenerateAsync(member, next);
            }
            catch (Exception error) when (!token.IsCancellationRequested)
            {
                logger.LogError(
                    LogDiagnostics.Sanitize(error),
                    "Voice change failed in guild {GuildId} ({ErrorType}).",
                    change.GuildId,
                    error.GetType().Name);
                await OnReady();
            }
        }
    }

    /// <summary>
    /// Checks the rental registration and current occupancy before deleting an empty room.
    /// </summary>
    /// <param name="channel">The channel the member left or the reconciliation worker found.</param>
    /// <returns>A task that completes after the room is removed or retained.</returns>
    private async Task RemoveEmptyAsync(SocketVoiceChannel channel)
    {
        if (!((IGuild)channel.Guild).Available || channel.ConnectedUsers.Count != 0)
            return;

        var gate = _gates[(int)(channel.Id % (ulong)_gates.Length)];
        await gate.WaitAsync();
        try
        {
            var row = await database.FetchOneAsync<RentedChannel>(x => x.ChannelId == channel.Id && x.GuildId == channel.Guild.Id);
            if (row is null || !((IGuild)channel.Guild).Available ||
                channel.Guild.GetVoiceChannel(channel.Id) is not { } live || live.ConnectedUsers.Count != 0)
                return;

            try
            {
                await live.DeleteAsync();
            }
            catch (HttpException e) when (e.DiscordCode == DiscordErrorCode.UnknownChannel)
            {
                // Discord already removed the room. Its database record still needs cleanup.
            }

            await database.ForgetVoiceChannelAsync(row.GuildId, row.ChannelId);
        }
        finally
        {
            gate.Release();
        }
    }

    /// <summary>
    /// Creates and registers a room, applies the renter overwrite and moves the member if still connected.
    /// </summary>
    /// <param name="member">The member who joined the generator.</param>
    /// <param name="generator">The generator supplying the category, position and permission overwrites.</param>
    /// <returns>
    /// A task that completes after moving the member. Setup failures trigger a cleanup request and propagate to the
    /// caller.
    /// </returns>
    private async Task GenerateAsync(SocketGuildUser member, SocketVoiceChannel generator)
    {
        var guild = generator.Guild;
        var config = await database.FetchOneAsync<GuildConfig>(c => c.GuildId == guild.Id) ?? new GuildConfig(guild);
        var names = config.RentNames;
        string template = names is { Count: > 0 } ? names[Random.Shared.Next(names.Count)] : "{0}'s Room";
        string name = template.Replace("{0}", member.DisplayName);
        if (member.VoiceChannel?.Id != generator.Id)
            return;

        var room = await guild.CreateVoiceChannelAsync(name, properties =>
        {
            properties.CategoryId = generator.CategoryId;
            properties.Position = generator.Position;
            properties.PermissionOverwrites = generator.PermissionOverwrites.ToList();
        });

        try
        {
            await database.SaveAsync(new RentedChannel(room, member));
            await room.AddPermissionOverwriteAsync(member, policy.ForGuild(guild.Id));
            if (member.VoiceChannel?.Id != generator.Id)
                throw new InvalidOperationException("The member already left the generator.");
            await member.ModifyAsync(properties => properties.Channel = room);
        }
        catch
        {
            // ChannelCreated can be waiting behind the current voice event on the gateway.
            // Recheck from the worker after the callback returns. Never delete an occupied room.
            if (!_failedRooms.Writer.TryWrite(new FailedRoom(guild.Id, room, generator.CategoryId)))
                logger.LogError("Review unconfirmed rental {GuildId}/{RoomId}. Cleanup queue full or closed.", guild.Id, room.Id);

            throw;
        }
    }

    /// <summary>
    /// Rechecks failed creations after gateway updates and removes rooms that are safe to delete.
    /// </summary>
    /// <param name="token">The token signaled when the host requests shutdown.</param>
    /// <returns>A task that processes failed rentals until the queue closes or the host stops.</returns>
    private async Task CleanupFailuresAsync(CancellationToken token)
    {
        await foreach (var failed in _failedRooms.Reader.ReadAllAsync(token))
        {
            try
            {
                for (int attempt = 0; attempt < 10 && client.GetGuild(failed.GuildId)?.GetVoiceChannel(failed.Room.Id) is null; attempt++)
                    await Task.Delay(200, token);

                if (client.GetGuild(failed.GuildId) is { } guild &&
                    await DiscordCreation.UndoChannelAsync(guild, failed.Room, failed.ParentId))
                {
                    await database.ForgetVoiceChannelAsync(failed.GuildId, failed.Room.Id);
                    continue;
                }

                logger.LogWarning("Review rental {GuildId}/{RoomId}. Occupied, modified or unavailable.", failed.GuildId, failed.Room.Id);
            }
            catch (Exception error) when (!token.IsCancellationRequested)
            {
                logger.LogError(
                    LogDiagnostics.Sanitize(error),
                    "Review rental {GuildId}/{RoomId}. Cleanup failed ({ErrorType}).",
                    failed.GuildId,
                    failed.Room.Id,
                    error.GetType().Name);
            }
        }
    }

    /// <summary>
    /// Identifies a partially created rental for a later safety check.
    /// </summary>
    /// <param name="GuildId">The ID of the guild that owns the channel.</param>
    /// <param name="Room">The room returned by Discord.</param>
    /// <param name="ParentId">The original category ID, or <see langword="null"/> if the room had no parent.</param>
    private sealed record FailedRoom(ulong GuildId, Discord.Rest.RestVoiceChannel Room, ulong? ParentId);

    /// <summary>Captures a transition without holding mutable gateway objects in the queue.</summary>
    /// <param name="GuildId">The affected guild.</param>
    /// <param name="MemberId">The member ID, or zero for a destroyed channel.</param>
    /// <param name="Previous">The channel the member left.</param>
    /// <param name="Next">The channel the member entered.</param>
    /// <param name="Destroyed">The deleted channel ID, if applicable.</param>
    private sealed record VoiceChange(ulong GuildId, ulong MemberId, ulong? Previous, ulong? Next, ulong? Destroyed);
}
