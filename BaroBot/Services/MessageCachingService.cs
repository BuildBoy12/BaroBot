// -----------------------------------------------------------------------
// <copyright file="MessageCachingService.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Services;

using System.Diagnostics;
using System.Threading.Channels;
using BaroBot.API;
using Discord;
using Discord.WebSocket;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Hosting;

/// <summary>
/// Loads channel histories on demand. The hosted service owns the work so a slash
/// command can return an indexing notice without cancelling the scan.
/// </summary>
public sealed class MessageCachingService : BackgroundService
{
    private const int PageSize = 100;
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(15);
    private readonly DiscordSocketClient _client;
    private readonly DatabaseService _database;
    private readonly IMemoryCache _memory;
    private readonly Lock _sync = new();
    private readonly Channel<Scan> _queue = Channel.CreateBounded<Scan>(1024);
    private readonly Channel<Removal> _removals = Channel.CreateBounded<Removal>(2048);
    private readonly Dictionary<ulong, Scan> _pending = new();
    private readonly Dictionary<ulong, ulong> _guildByChannel = new();
    private readonly HashSet<Removal> _deleting = new();

    /// <summary>Initializes a new instance of the <see cref="MessageCachingService"/> class.</summary>
    /// <param name="client">The bot client.</param>
    /// <param name="database">The existing database service.</param>
    /// <param name="memory">The process-local snapshot cache.</param>
    public MessageCachingService(DiscordSocketClient client, DatabaseService database, IMemoryCache memory)
    {
        _client = client;
        _database = database;
        _memory = memory;
    }

    /// <inheritdoc />
    public override async Task StartAsync(CancellationToken cancellationToken)
    {
        await base.StartAsync(cancellationToken);
        _client.MessageDeleted += OnMessageDeleted;
        _client.MessagesBulkDeleted += OnMessagesBulkDeleted;
        _client.ChannelDestroyed += OnChannelDestroyed;
        _client.LeftGuild += OnLeftGuild;
    }

    /// <inheritdoc />
    public override Task StopAsync(CancellationToken cancellationToken)
    {
        _client.MessageDeleted -= OnMessageDeleted;
        _client.MessagesBulkDeleted -= OnMessagesBulkDeleted;
        _client.ChannelDestroyed -= OnChannelDestroyed;
        _client.LeftGuild -= OnLeftGuild;
        _queue.Writer.TryComplete();
        lock (_sync)
        {
            foreach (var scan in _pending.Values)
                scan.Result.TrySetCanceled();
        }

        _removals.Writer.TryComplete();
        return base.StopAsync(cancellationToken);
    }

    /// <summary>
    /// Excludes deleted message IDs from a collection of cached message IDs without modifying the original array.
    /// </summary>
    /// <param name="ids">The array of unique cached message IDs.</param>
    /// <param name="deleted">The set of deleted message IDs to exclude.</param>
    /// <returns>
    /// An array containing the remaining message IDs in their original order.
    /// The original array is returned if either collection is empty or the sole deleted ID is absent.
    /// </returns>
    /// <remarks>
    /// Single-message deletions use direct array copying to avoid unnecessary enumeration.
    /// The original array remains unchanged to preserve snapshots held by concurrent operations.
    /// </remarks>
    internal static ulong[] Exclude(ulong[] ids, HashSet<ulong> deleted)
    {
        if (deleted.Count == 0 || ids.Length == 0)
            return ids;

        if (deleted.Count != 1)
            return ids.Where(id => !deleted.Contains(id)).ToArray();

        int index = Array.IndexOf(ids, deleted.First());
        if (index < 0)
            return ids;

        ulong[] remaining = new ulong[ids.Length - 1];
        Array.Copy(ids, remaining, index);
        Array.Copy(ids, index + 1, remaining, index, remaining.Length - index);
        return remaining;
    }

    /// <summary>
    /// Snapshots are shared with callers. Never mutate a published array in place.
    /// </summary>
    /// <param name="channel">The channel to get message ids from.</param>
    /// <returns>An array of message ids.</returns>
    internal Task<ulong[]?> GetIdsAsync(SocketTextChannel channel)
    {
        lock (_sync)
        {
            if (_client.GetGuild(channel.Guild.Id)?.GetTextChannel(channel.Id) is null)
                return Task.FromResult<ulong[]?>(null);

            if (_memory.TryGetValue(new CacheKey(channel.Id), out Snapshot? cached) && cached is not null)
                return Task.FromResult<ulong[]?>(cached.Ids);

            if (_pending.TryGetValue(channel.Id, out var pending))
                return pending.Result.Task;

            var scan = new Scan(channel.Guild.Id, channel.Id);

            // A cold read can still see rows whose asynchronous DELETE has not committed.
            foreach (var removal in _deleting)
            {
                if (removal.GuildId == channel.Guild.Id &&
                    (removal.ChannelId == 0 || removal.ChannelId == channel.Id))
                    return Task.FromResult<ulong[]?>(null);

                if (removal.ChannelId == channel.Id)
                    scan.Deleted.UnionWith(removal.Ids);
            }

            _pending.Add(channel.Id, scan);
            if (!_queue.Writer.TryWrite(scan))
            {
                _pending.Remove(channel.Id);
                scan.Result.TrySetResult(null);
                Log.Warn($"Quote scan queue is full or closed. Pending scans: {_pending.Count}.");
            }
            else
            {
                _guildByChannel[channel.Id] = channel.Guild.Id;
            }

            return scan.Result.Task;
        }
    }

    /// <summary>
    /// Handles a missing message discovered by /randomquote pull after downtime.
    /// </summary>
    /// <param name="channel">The channel the message was sent in.</param>
    /// <param name="messageId">The ID of the message.</param>
    /// <exception cref="InvalidOperationException">Indicates a failure to remove the quote from the database.</exception>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation.</returns>
    internal async Task ForgetAsync(SocketTextChannel channel, ulong messageId)
    {
        if (!await QueueRemovalAsync(channel.Id, [messageId], waitForCommit: true))
            throw new InvalidOperationException("Could not remove the missing quote from the database.");
    }

    /// <inheritdoc />
    protected override Task ExecuteAsync(CancellationToken stoppingToken)
        => Task.WhenAll(WorkerAsync(stoppingToken), WorkerAsync(stoppingToken), RemoveAsync());

    private Task<bool> OnMessageDeleted(Cacheable<IMessage, ulong> message, Cacheable<IMessageChannel, ulong> channel)
        => QueueRemovalAsync(channel.Id, [message.Id]);

    private Task<bool> OnMessagesBulkDeleted(IReadOnlyCollection<Cacheable<IMessage, ulong>> messages, Cacheable<IMessageChannel, ulong> channel)
        => QueueRemovalAsync(channel.Id, messages.Select(message => message.Id).ToHashSet());

    private Task OnChannelDestroyed(SocketChannel channel) => channel is SocketGuildChannel guildChannel
        ? RetireAsync(guildChannel.Guild.Id, channel.Id)
        : Task.CompletedTask;

    // GuildUnavailable is deliberately not subscribed. A transient outage keeps the index.
    private Task<bool> OnLeftGuild(SocketGuild guild) => RetireAsync(guild.Id, null);

    private Task<bool> RetireAsync(ulong guildId, ulong? channelId)
    {
        Removal removal;
        lock (_sync)
        {
            var keys = _guildByChannel.Where(pair => pair.Value == guildId &&
                (!channelId.HasValue || pair.Key == channelId.Value)).Select(pair => pair.Key).ToArray();
            List<Task> pages = new();
            foreach (var id in keys)
            {
                _guildByChannel.Remove(id);
                _memory.Remove(new CacheKey(id));
                if (_pending.TryGetValue(id, out var scan))
                {
                    scan.Retired = true;
                    pages.Add(scan.PageFinished);
                }
            }

            // Even a channel never loaded in this process may have old rows in MySQL.
            removal = new Removal(channelId ?? 0, [], Task.WhenAll(pages), guildId);
            _deleting.Add(removal);
        }

        return SubmitAsync(removal, false);
    }

    private Task<bool> QueueRemovalAsync(ulong channelId, HashSet<ulong> ids, bool waitForCommit = false)
    {
        if (ids.Count == 0)
            return Task.FromResult(true);

        Removal removal;
        lock (_sync)
        {
            if (_memory.TryGetValue(new CacheKey(channelId), out Snapshot? cached) && cached is not null)
                cached.Ids = Exclude(cached.Ids, ids);

            _pending.TryGetValue(channelId, out var scan);
            scan?.Deleted.UnionWith(ids);
            removal = new Removal(channelId, ids, scan?.PageFinished ?? Task.CompletedTask);
            _deleting.Add(removal);
        }

        return SubmitAsync(removal, waitForCommit);
    }

    private async Task<bool> SubmitAsync(Removal removal, bool waitForCommit)
    {
        try
        {
            if (!_removals.Writer.TryWrite(removal))
            {
                Log.Warn("Quote delete queue at capacity. Waiting for a free slot.");
                await _removals.Writer.WriteAsync(removal);
            }

            return !waitForCommit || await removal.Committed.Task;
        }
        catch (ChannelClosedException)
        {
            lock (_sync)
                _deleting.Remove(removal);

            Log.Warn("Quote deletion arrived during shutdown.");
            return false;
        }
    }

    // Drain queued removals at shutdown while DatabaseService is still running.
    private async Task RemoveAsync()
    {
        await foreach (var removal in _removals.Reader.ReadAllAsync())
        {
            bool committed = false;
            try
            {
                // A page already being inserted must commit before its IDs are deleted.
                // Later pages consult Scan.Deleted before writing.
                await removal.PageFinished;

                for (int attempt = 1; ; attempt++)
                {
                    try
                    {
                        if (removal.GuildId is ulong guild)
                            await _database.PurgeQuoteIndexAsync(guild, removal.ChannelId == 0 ? null : removal.ChannelId);
                        else
                            await _database.RemoveQuoteIdsAsync(removal.ChannelId, removal.Ids.ToArray());

                        committed = true;
                        break;
                    }
                    catch (Exception error) when (attempt < 3)
                    {
                        Log.Warn($"Quote cleanup retry {attempt} ({error.GetType().Name}).");
                        await Task.Delay(TimeSpan.FromSeconds(attempt));
                    }
                }
            }
            catch (Exception exception)
            {
                Log.Error($"Quote cleanup failed for guild {removal.GuildId}, channel {removal.ChannelId}, IDs {removal.Ids.Count}. {exception.GetType().Name}");
            }
            finally
            {
                lock (_sync)
                    _deleting.Remove(removal);

                removal.Committed.TrySetResult(committed);
            }
        }
    }

    private async Task WorkerAsync(CancellationToken token)
    {
        await foreach (var scan in _queue.Reader.ReadAllAsync(token))
        {
            ulong[]? ids = null;
            try
            {
                if (!scan.Retired)
                    ids = await LoadAsync(scan, token);
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
                scan.Result.TrySetCanceled(token);
                return;
            }
            catch (Exception exception)
            {
                Log.Error($"Quote indexing failed for channel {scan.ChannelId}: {exception}");
            }
            finally
            {
                lock (_sync)
                {
                    if (scan.Retired)
                        ids = null;

                    if (ids is not null)
                    {
                        ids = Exclude(ids, scan.Deleted);
                        _memory.Set(new CacheKey(scan.ChannelId), new Snapshot(ids), Lifetime);
                    }

                    _pending.Remove(scan.ChannelId);
                    scan.Result.TrySetResult(ids);
                }
            }
        }
    }

    private async Task<ulong[]> LoadAsync(Scan scan, CancellationToken token)
    {
        Stopwatch timer = Stopwatch.StartNew();
        var ids = await _database.ReadQuoteIdsAsync(scan.GuildId, scan.ChannelId, token);
        int originalCount = ids.Count;
        ulong cursor = ids.Count == 0 ? 1UL : ids.Max();

        var options = new RequestOptions { CancelToken = token };
        if (await _client.Rest.GetChannelAsync(scan.ChannelId, options) is not ITextChannel channel ||
            channel.GuildId != scan.GuildId)
            throw new InvalidOperationException($"Quote channel {scan.ChannelId} is unavailable.");

        while (true)
        {
            token.ThrowIfCancellationRequested();
            if (scan.Retired)
                break;
            var page = await channel.GetMessagesAsync(cursor, Direction.After, PageSize, options: options).FlattenAsync();
            ulong[] next = page.Select(message => message.Id).Where(id => id > cursor).Distinct().ToArray();
            if (next.Length == 0)
                break;

            await StorePageAsync(scan, next, token);
            ids.AddRange(next);

            // Use the original Discord page for pagination, even if every ID was deleted.
            cursor = next.Max();
            if ((ids.Count - originalCount) % 5000 == 0)
                Log.Info($"Quote index {scan.ChannelId} scanned {ids.Count:N0} IDs after {timer.Elapsed.TotalSeconds:F1}s.");

            if (next.Length < PageSize)
                break;
        }

        Log.Info($"Quote index {scan.ChannelId} loaded {originalCount:N0} saved IDs and scanned {ids.Count - originalCount:N0} new IDs in {timer.Elapsed.TotalSeconds:F1}s.");
        return ids.ToArray();
    }

    private async Task StorePageAsync(Scan scan, ulong[] page, CancellationToken token)
    {
        TaskCompletionSource finished = new(TaskCreationOptions.RunContinuationsAsynchronously);
        lock (_sync)
        {
            if (scan.Retired)
                return;

            page = Exclude(page, scan.Deleted);
            if (page.Length == 0)
                return;

            scan.PageFinished = finished.Task;
        }

        try
        {
            await _database.StoreQuotePageAsync(scan.GuildId, scan.ChannelId, page, token);
        }
        finally
        {
            finished.TrySetResult();
        }
    }

    private readonly record struct CacheKey(ulong ChannelId);

    private sealed class Snapshot(ulong[] ids)
    {
        public ulong[] Ids { get; set; } = ids;
    }

    private sealed class Scan(ulong guildId, ulong channelId)
    {
#pragma warning disable SA1401
        public volatile bool Retired;
#pragma warning restore SA1401

        public ulong GuildId { get; } = guildId;
        public ulong ChannelId { get; } = channelId;

        public HashSet<ulong> Deleted { get; } = new();
        public Task PageFinished { get; set; } = Task.CompletedTask;
        public TaskCompletionSource<ulong[]?> Result { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    private sealed class Removal(ulong channelId, HashSet<ulong> ids, Task pageFinished, ulong? guildId = null)
    {
        public ulong? GuildId { get; } = guildId;
        public ulong ChannelId { get; } = channelId;
        public HashSet<ulong> Ids { get; } = ids;
        public Task PageFinished { get; } = pageFinished;
        public TaskCompletionSource<bool> Committed { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }
}
