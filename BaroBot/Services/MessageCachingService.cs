// -----------------------------------------------------------------------
// <copyright file="MessageCachingService.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Services;

using System.Diagnostics;
using System.Threading.Channels;
using Discord;
using Discord.WebSocket;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

/// <summary>
/// Loads channel histories on demand. The hosted service owns the work so a slash
/// command can return an indexing notice without cancelling the scan.
/// </summary>
public sealed class MessageCachingService : BackgroundService
{
    private const int PageSize = 100;
    private const int DeletionLimit = 2048;
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(15);
    private readonly DiscordSocketClient _client;
    private readonly DatabaseService _database;
    private readonly IMemoryCache _memory;
    private readonly Lock _sync = new();
    private readonly Channel<Scan> _queue = Channel.CreateBounded<Scan>(1024);
    private readonly QuoteDeletionQueue _removals;
    private readonly Dictionary<ulong, Scan> _pending = new();
    private readonly Dictionary<ulong, ulong> _guildByChannel = new();
    private readonly QuoteDeletionFilters _deleting = new(DeletionLimit);
    private readonly ILogger<MessageCachingService> _logger;

    /// <summary>Initializes a new instance of the <see cref="MessageCachingService"/> class.</summary>
    /// <param name="client">The bot client.</param>
    /// <param name="database">The existing database service.</param>
    /// <param name="memory">The process-local snapshot cache.</param>
    /// <param name="logger">The host logger for structured operational events.</param>
    public MessageCachingService(
        DiscordSocketClient client,
        DatabaseService database,
        IMemoryCache memory,
        ILogger<MessageCachingService> logger)
    {
        _logger = logger;
        _client = client;
        _database = database;
        _memory = memory;
        _removals = new QuoteDeletionQueue(QuoteDeletionQueue.DefaultDirectory, TimeProvider.System, DeletionLimit, logger);
    }

    /// <summary>
    /// Restores pending quote deletions and starts indexing before subscribing to Discord events.
    /// </summary>
    /// <param name="cancellationToken">The token supplied by the host for startup.</param>
    /// <returns>A task that completes when the service has initialized.</returns>
    public override async Task StartAsync(CancellationToken cancellationToken)
    {
        _removals.Start(_deleting.Add);
        await base.StartAsync(cancellationToken);
        _client.MessageDeleted += OnMessageDeleted;
        _client.MessagesBulkDeleted += OnMessagesBulkDeleted;
        _client.ChannelDestroyed += OnChannelDestroyed;
        _client.LeftGuild += OnLeftGuild;
    }

    /// <summary>
    /// Unsubscribes from Discord, cancels pending scans and stops the deletion worker.
    /// </summary>
    /// <param name="cancellationToken">The token supplied by the host for shutdown.</param>
    /// <returns>A task that represents the shutdown operation.</returns>
    public override async Task StopAsync(CancellationToken cancellationToken)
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

        _removals.Stop();
        try
        {
            await _removals.DrainAsync().WaitAsync(cancellationToken);
        }
        finally
        {
            await base.StopAsync(cancellationToken);
        }
    }

    /// <summary>
    /// Releases background service resources and the exclusive lock on the quote journal.
    /// </summary>
    public override void Dispose()
    {
        base.Dispose();
        _removals.Dispose();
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
    /// Returns a channel snapshot or shares the result of a pending scan with other callers.
    /// </summary>
    /// <param name="channel">The text channel whose quote IDs are requested.</param>
    /// <returns>
    /// A task that returns the eligible message IDs, or <see langword="null"/> when the index is unavailable. An empty
    /// array represents an indexed channel with no messages.
    /// </returns>
    internal Task<ulong[]?> GetIdsAsync(SocketTextChannel channel)
    {
        lock (_sync)
        {
            if (_deleting.Paused || _removals.Full || _client.GetGuild(channel.Guild.Id)?.GetTextChannel(channel.Id) is null)
                return Task.FromResult<ulong[]?>(null);

            if (_memory.TryGetValue(new CacheKey(channel.Id), out Snapshot? cached) && cached is not null)
                return Task.FromResult<ulong[]?>(cached.Ids);

            if (_pending.TryGetValue(channel.Id, out var pending))
                return pending.Result.Task;

            var scan = new Scan(channel.Guild.Id, channel.Id);

            // A cold read can still see rows whose asynchronous DELETE has not committed.
            if (!_deleting.AllowScan(channel.Guild.Id, channel.Id, scan.Deleted))
                return Task.FromResult<ulong[]?>(null);

            _pending.Add(channel.Id, scan);
            if (!_queue.Writer.TryWrite(scan))
            {
                _pending.Remove(channel.Id);
                scan.Result.TrySetResult(null);
                _logger.LogWarning("Quote scan queue is full or closed. Pending scans: {PendingScans}.", _pending.Count);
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

    /// <summary>
    /// Supervises both channel indexers, the disk writer and the deletion consumer.
    /// </summary>
    /// <param name="stoppingToken">The token signaled when the host requests shutdown.</param>
    /// <returns>A task that represents the lifetime of the background service.</returns>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var lifetime = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
        var tasks = new[]
        {
            WorkerAsync(lifetime.Token),
            WorkerAsync(lifetime.Token),
            _removals.RunAsync(DeleteAsync, Committed, lifetime.Token, PageWriting),
            _removals.DrainAsync(),
        };

        // A failed journal or reader must surface to the host even when both indexers are idle.
        var first = await Task.WhenAny(tasks);
        if (first.IsFaulted)
        {
            _logger.LogCritical(LogDiagnostics.Sanitize(first.Exception!), "The quote worker stopped unexpectedly.");
            _queue.Writer.TryComplete();
            _removals.Stop();
            await lifetime.CancelAsync();
        }

        await Task.WhenAll(tasks);
    }

    /// <summary>
    /// Queues removal of a deleted message even when its content is absent from the socket cache.
    /// </summary>
    /// <param name="message">The deleted message reference.</param>
    /// <param name="channel">The source channel reference.</param>
    /// <returns>
    /// A task that returns <see langword="true"/> if cleanup was accepted or <see langword="false"/> if the queue
    /// closed.
    /// </returns>
    private Task<bool> OnMessageDeleted(Cacheable<IMessage, ulong> message, Cacheable<IMessageChannel, ulong> channel)
        => QueueRemovalAsync(channel.Id, [message.Id]);

    /// <summary>
    /// Deduplicates the IDs in a bulk deletion before scheduling cleanup.
    /// </summary>
    /// <param name="messages">The deleted message references.</param>
    /// <param name="channel">The source channel reference.</param>
    /// <returns>
    /// A task that returns <see langword="true"/> for an empty or accepted batch, or <see langword="false"/> if the
    /// queue closed.
    /// </returns>
    private Task<bool> OnMessagesBulkDeleted(IReadOnlyCollection<Cacheable<IMessage, ulong>> messages, Cacheable<IMessageChannel, ulong> channel)
        => QueueRemovalAsync(channel.Id, messages.Select(message => message.Id).ToHashSet());

    /// <summary>
    /// Retires the quote index of a deleted guild channel.
    /// </summary>
    /// <param name="channel">The channel removed by Discord.</param>
    /// <returns>A task that completes after the purge is submitted or a non-guild channel is ignored.</returns>
    private Task OnChannelDestroyed(SocketChannel channel) => channel is SocketGuildChannel guildChannel
        ? RetireAsync(guildChannel.Guild.Id, channel.Id)
        : Task.CompletedTask;

    /// <summary>
    /// Retires every channel index for a guild the bot has left.
    /// </summary>
    /// <param name="guild">The guild that removed the bot or that the bot left.</param>
    /// <returns>
    /// A task that returns <see langword="true"/> if the purge was accepted or <see langword="false"/> if the queue
    /// closed.
    /// </returns>
    /// <remarks>A temporary guild outage leaves the index intact.</remarks>
    private Task<bool> OnLeftGuild(SocketGuild guild) => RetireAsync(guild.Id, null);

    /// <summary>
    /// Evicts affected snapshots, retires their scans and queues a purge after outstanding page writes.
    /// </summary>
    /// <param name="guildId">The ID of the guild that owns the channel.</param>
    /// <param name="channelId">The channel to retire, or <see langword="null"/> for all channels in the guild.</param>
    /// <returns>
    /// A task that returns <see langword="true"/> if the purge was accepted or <see langword="false"/> during
    /// shutdown.
    /// </returns>
    private async Task<bool> RetireAsync(ulong guildId, ulong? channelId)
    {
        QuoteDelete removal;
        lock (_sync)
        {
            var keys = _guildByChannel.Where(pair => pair.Value == guildId &&
                (!channelId.HasValue || pair.Key == channelId.Value)).Select(pair => pair.Key).ToArray();
            foreach (var id in keys)
            {
                _guildByChannel.Remove(id);
                _memory.Remove(new CacheKey(id));
                if (_pending.TryGetValue(id, out var scan))
                    scan.Retired = true;
            }

            // Even a channel never loaded in this process may have old rows in MySQL.
            removal = new QuoteDelete(Guid.NewGuid(), guildId, channelId ?? 0, []);
            _deleting.Add(removal);
        }

        return await _removals.SubmitAsync(removal, false);
    }

    /// <summary>
    /// Excludes deleted IDs from current and pending snapshots before submitting a database deletion.
    /// </summary>
    /// <param name="channelId">The ID of the channel to process.</param>
    /// <param name="ids">The unique message IDs to exclude.</param>
    /// <param name="waitForCommit">
    /// <see langword="true"/> to await the first deletion attempt, or <see langword="false"/> to return after
    /// enqueueing.
    /// </param>
    /// <returns>
    /// A task that returns <see langword="true"/> for an empty set or a successful submission at the requested
    /// completion stage.
    /// </returns>
    private async Task<bool> QueueRemovalAsync(ulong channelId, HashSet<ulong> ids, bool waitForCommit = false)
    {
        if (ids.Count == 0)
            return true;

        QuoteDelete removal;
        lock (_sync)
        {
            if (_memory.TryGetValue(new CacheKey(channelId), out Snapshot? cached) && cached is not null)
                cached.Ids = Exclude(cached.Ids, ids);

            removal = new QuoteDelete(Guid.NewGuid(), null, channelId, ids.ToArray());
            _deleting.Add(removal);
            if (_pending.TryGetValue(channelId, out var scan) && !scan.Retired)
            {
                if (_deleting.Paused || scan.Deleted.Count + ids.Count > DeletionLimit * PageSize)
                    scan.Retired = true;
                else
                    scan.Deleted.UnionWith(ids);
            }
        }

        return await _removals.SubmitAsync(removal, waitForCommit);
    }

    /// <summary>Prevents a deletion from racing a page transaction without retaining a task per deletion.</summary>
    /// <param name="entry">The pending message batch, channel purge or guild purge.</param>
    /// <returns>True if an overlapping page write must finish before the delete can be attempted.</returns>
    private bool PageWriting(QuoteDelete entry)
    {
        lock (_sync)
        {
            return entry.ChannelId == 0
                ? _pending.Values.Any(page => page.GuildId == entry.GuildId && page.Writing)
                : _pending.TryGetValue(entry.ChannelId, out var scan) && scan.Writing;
        }
    }

    /// <summary>
    /// Applies a message deletion, channel purge or guild purge to the persistent quote index.
    /// </summary>
    /// <param name="removal">The journal entry that identifies the rows to remove.</param>
    /// <returns>A task that completes when the database operation succeeds.</returns>
    private Task DeleteAsync(QuoteDelete removal) =>
        removal.GuildId is ulong guild
            ? _database.PurgeQuoteIndexAsync(guild, removal.ChannelId == 0 ? null : removal.ChannelId)
            : _database.RemoveQuoteIdsAsync(removal.ChannelId, removal.Ids);

    /// <summary>
    /// Removes the filter for a deletion after the worker has finished its persistent cleanup.
    /// </summary>
    /// <param name="removal">The entry that no longer needs to exclude IDs from new scans.</param>
    private void Committed(QuoteDelete removal)
    {
        lock (_sync)
            _deleting.Remove(removal);
    }

    /// <summary>
    /// Processes queued channel scans and publishes their results after excluding concurrent deletions.
    /// </summary>
    /// <param name="token">The token signaled when the host requests shutdown.</param>
    /// <returns>A task that runs until the scan queue closes or cancellation is requested.</returns>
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
                _logger.LogError(
                    LogDiagnostics.Sanitize(exception),
                    "Quote indexing failed for channel {ChannelId}: {ErrorType}",
                    scan.ChannelId,
                    exception.GetType().Name);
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

    /// <summary>
    /// Loads saved message IDs and pages through newer Discord messages using the highest known ID.
    /// </summary>
    /// <param name="scan">The channel scan to populate.</param>
    /// <param name="token">The token that cancels the operation.</param>
    /// <returns>A task that returns saved and newly discovered IDs before final deletion filtering.</returns>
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
            {
                _logger.LogInformation(
                    "Quote index {ChannelId} scanned {MessageCount:N0} IDs after {ElapsedSeconds:F1}s.",
                    scan.ChannelId,
                    ids.Count,
                    timer.Elapsed.TotalSeconds);
            }

            if (next.Length < PageSize)
                break;
        }

        _logger.LogInformation(
            "Quote index {ChannelId} loaded {SavedCount:N0} saved IDs and scanned {NewCount:N0} new IDs in {ElapsedSeconds:F1}s.",
            scan.ChannelId,
            originalCount,
            ids.Count - originalCount,
            timer.Elapsed.TotalSeconds);
        return ids.ToArray();
    }

    /// <summary>
    /// Filters pending deletions and marks the channel busy for the duration of the page transaction.
    /// </summary>
    /// <param name="scan">The scan whose deletion exclusions apply.</param>
    /// <param name="page">The message IDs in the current Discord page.</param>
    /// <param name="token">The token that cancels the operation.</param>
    /// <returns>A task that completes after the page is written or skipped.</returns>
    private async Task StorePageAsync(Scan scan, ulong[] page, CancellationToken token)
    {
        lock (_sync)
        {
            if (scan.Retired)
                return;

            page = Exclude(page, scan.Deleted);
            if (page.Length == 0)
                return;

            scan.Writing = true;
        }

        try
        {
            await _database.StoreQuotePageAsync(scan.GuildId, scan.ChannelId, page, token);
        }
        finally
        {
            lock (_sync)
                scan.Writing = false;
        }
    }

    /// <summary>
    /// Identifies a cached snapshot by its Discord channel ID.
    /// </summary>
    /// <param name="ChannelId">The ID of the channel to process.</param>
    private readonly record struct CacheKey(ulong ChannelId);

    /// <summary>
    /// Holds the current message ID array for a channel.
    /// </summary>
    /// <param name="ids">The initial array of eligible message IDs.</param>
    private sealed class Snapshot(ulong[] ids)
    {
        /// <summary>
        /// Gets or sets the snapshot array. Published arrays are replaced as a whole when messages are deleted.
        /// </summary>
        public ulong[] Ids { get; set; } = ids;
    }

    /// <summary>
    /// Coordinates a single channel scan shared by concurrent quote requests.
    /// </summary>
    /// <param name="guildId">The ID of the guild that owns the channel.</param>
    /// <param name="channelId">The ID of the channel to process.</param>
    private sealed class Scan(ulong guildId, ulong channelId)
    {
        private volatile bool _retired;

        /// <summary>Gets or sets a value indicating whether the channel was retired during indexing.</summary>
        public bool Retired
        {
            get => _retired;
            set => _retired = value;
        }

        /// <summary>
        /// Gets the ID of the guild being indexed.
        /// </summary>
        public ulong GuildId { get; } = guildId;

        /// <summary>
        /// Gets the ID of the channel being indexed.
        /// </summary>
        public ulong ChannelId { get; } = channelId;

        /// <summary>
        /// Gets the IDs to exclude from page writes and the final snapshot.
        /// </summary>
        public HashSet<ulong> Deleted { get; } = new();

        /// <summary>
        /// Gets or sets a value indicating whether the database page transaction is in progress.
        /// </summary>
        public bool Writing { get; set; }

        /// <summary>
        /// Gets the completion source shared by requests waiting for this scan.
        /// </summary>
        public TaskCompletionSource<ulong[]?> Result { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }
}
