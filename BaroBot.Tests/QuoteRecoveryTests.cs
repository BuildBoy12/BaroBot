// -----------------------------------------------------------------------
// <copyright file="QuoteRecoveryTests.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Tests;

using System.Text.Json;
using BaroBot.Services;
using Xunit;

/// <summary>
/// Tests quote deletion recovery with a separate temporary journal for each test.
/// </summary>
public sealed class QuoteRecoveryTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("barobot-").FullName;
    private readonly TimeSpan _timeout = TimeSpan.FromSeconds(10);

    /// <summary>
    /// Verifies that an uncommitted deletion survives restart and filters the next index read.
    /// </summary>
    /// <returns>A task that completes after verifying replay, deletion and removal of the journal entry.</returns>
    [Fact]
    public async Task FailedBatchSurvivesRestartAndFiltersColdReadUntilCommit()
    {
        var entry = new QuoteDelete(Guid.NewGuid(), null, 42, [6, 8]);
        using (var queue = Open(_ => throw new InvalidOperationException()))
        {
            var worker = queue.RunAsync(
                _ => Task.FromException(new IOException()),
                _ => throw new InvalidOperationException(),
                CancellationToken.None);

            Assert.False(await queue.SubmitAsync(entry, true).WaitAsync(_timeout));
            queue.Stop();
            await worker.WaitAsync(_timeout);
        }

        List<QuoteDelete> restored = new();
        using (var replay = Open(restored.Add))
        {
            var pending = Assert.Single(restored);
            Assert.Equal(entry.Key, pending.Key);
            Assert.Equal(1, pending.Attempts);
            Assert.True(pending.RetryAt > DateTimeOffset.MinValue);
            HashSet<ulong> excluded = new();
            Assert.True(pending.AllowScan(1, 41, excluded));
            Assert.Empty(excluded);
            Assert.True(pending.AllowScan(1, 42, excluded));
            Assert.Equal(new ulong[] { 5, 7 }, MessageCachingService.Exclude([5, 6, 7, 8], excluded));

            var committed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var worker = replay.RunAsync(
                item =>
                {
                    Assert.Equal(entry.Ids, item.Ids);
                    return Task.CompletedTask;
                },
                item =>
                {
                    restored.RemoveAll(old => old.Key == item.Key);
                    committed.TrySetResult();
                },
                CancellationToken.None);

            await committed.Task.WaitAsync(_timeout);
            replay.Stop();
            await worker.WaitAsync(_timeout);
            Assert.Empty(restored);
        }

        using var clean = Open(restored.Add);
        Assert.Empty(restored);
    }

    /// <summary>
    /// Verifies that an unrelated channel can finish cleanup before a failed batch retries.
    /// </summary>
    /// <returns>A task that completes after verifying the order and number of attempts.</returns>
    [Fact]
    public async Task DelayedRetryDoesNotBlockAnotherChannel()
    {
        using var queue = Open(_ => throw new InvalidOperationException());
        int attempts = 0;
        var recovered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var order = new List<ulong>();

        // Seed both items first so even a slow test host has the second request ready.
        Assert.True(await queue.SubmitAsync(new QuoteDelete(Guid.NewGuid(), null, 11, [3]), false));
        Assert.True(await queue.SubmitAsync(new QuoteDelete(Guid.NewGuid(), null, 22, [5]), false));
        var worker = queue.RunAsync(
            item =>
            {
                if (item.ChannelId == 11 && ++attempts == 1)
                    throw new IOException();
                return Task.CompletedTask;
            },
            item =>
        {
            order.Add(item.ChannelId);
            if (item.ChannelId == 11)
                recovered.TrySetResult();
        },
            CancellationToken.None);

        await recovered.Task.WaitAsync(_timeout);
        queue.Stop();
        await worker.WaitAsync(_timeout);
        Assert.Equal(new ulong[] { 22, 11 }, order);
        Assert.Equal(2, attempts);
        Assert.Empty(Directory.GetFiles(_directory, "*.pending"));
    }

    /// <summary>
    /// Verifies that a pending page write delays only its own deletion.
    /// </summary>
    /// <returns>A task that completes once both deletions have been observed.</returns>
    [Fact]
    public async Task PendingPageFinishesBeforeItsDeleteAndDoesNotHoldUpOtherDeletes()
    {
        using var queue = Open(_ => throw new InvalidOperationException());
        var page = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var worker = queue.RunAsync(
            _ => Task.CompletedTask,
            _ => { },
            CancellationToken.None,
            entry => entry.ChannelId == 33 && !page.Task.IsCompleted);
        var first = queue.SubmitAsync(new QuoteDelete(Guid.NewGuid(), 1, 33, []), true);
        Assert.True(await queue.SubmitAsync(new QuoteDelete(Guid.NewGuid(), 2, 44, []), true).WaitAsync(_timeout));
        Assert.False(first.IsCompleted);
        page.TrySetResult();
        Assert.True(await first.WaitAsync(_timeout));
        queue.Stop();
        await worker.WaitAsync(_timeout);
    }

    /// <summary>
    /// Verifies that a pending channel or guild purge blocks only the affected scans.
    /// </summary>
    [Fact]
    public void PurgesOnlyBlockMatchingScans()
    {
        var channel = new QuoteDelete(Guid.NewGuid(), 1, 111, []);
        Assert.False(channel.AllowScan(1, 111, []));
        Assert.True(channel.AllowScan(1, 112, []));
        var guild = new QuoteDelete(Guid.NewGuid(), 1, 0, []);
        Assert.False(guild.AllowScan(1, 112, []));
        Assert.True(guild.AllowScan(2, 222, []));
    }

    /// <summary>
    /// Checks exponential retry intervals and the one-minute cap.
    /// </summary>
    [Fact]
    public void RetryDelayIsBounded()
    {
        Assert.Equal(TimeSpan.FromSeconds(1), QuoteDeletionQueue.Backoff(1));
        Assert.Equal(TimeSpan.FromSeconds(4), QuoteDeletionQueue.Backoff(3));
        Assert.Equal(TimeSpan.FromMinutes(1), QuoteDeletionQueue.Backoff(500));
    }

    /// <summary>
    /// Verifies that a guild purge with individual message IDs is rejected.
    /// </summary>
    [Fact]
    public void InvalidRecordCannotBeReplayedAsAGuildPurge()
    {
        var invalid = new QuoteDelete(Guid.NewGuid(), 1, 0, [15]);
        Assert.Throws<InvalidDataException>(invalid.Validate);
    }

    /// <summary>
    /// Checks that a missing channel ID fails deserialization before a purge can run.
    /// </summary>
    [Fact]
    public void MissingChannelIdCannotDefaultToAGuildPurge()
    {
        const string json = """{"Key":"01234567-89ab-cdef-0123-456789abcdef","GuildId":1,"Ids":[]}""";
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<QuoteDelete>(json));
    }

    /// <summary>Verifies nonblocking admission and replay beyond the scan pause threshold.</summary>
    /// <returns>A task that completes after recovering every batch without a running database worker.</returns>
    [Fact]
    public async Task FullDeletionQueueDoesNotBlockGateway()
    {
        using (var queue = new QuoteDeletionQueue(_directory, TimeProvider.System, 2))
        {
            queue.Start(_ => throw new InvalidOperationException());
            for (ulong id = 1; id <= 3; id++)
            {
                var accepted = queue.SubmitAsync(new QuoteDelete(Guid.NewGuid(), null, 10, [id]), false);
                Assert.True(accepted.IsCompletedSuccessfully);
                Assert.True(await accepted);
            }

            Assert.True(queue.Full);
            queue.Stop();
            await queue.DrainAsync().WaitAsync(_timeout);
        }

        List<QuoteDelete> restored = new();
        using var replay = new QuoteDeletionQueue(_directory, TimeProvider.System, 2);
        replay.Start(restored.Add);
        Assert.Equal(3, restored.Count);
        replay.Stop();
        await replay.DrainAsync().WaitAsync(_timeout);
    }

    /// <summary>Checks that a backlog larger than the writer buffer stays durable and replays with bounded filters.</summary>
    /// <returns>A task verifying that every spilled record is recovered and each exclusion is released.</returns>
    [Fact]
    public async Task DiskBacklogExceedsMemoryCapacityAndReplays()
    {
        const int batches = 145;
        var timeout = TimeSpan.FromSeconds(60);
        using (var writer = new QuoteDeletionQueue(_directory, TimeProvider.System, 3))
        {
            writer.Start(_ => throw new InvalidOperationException());
            for (int i = 1; i <= batches; i++)
            {
                var entry = new QuoteDelete(Guid.NewGuid(), null, 42, [(ulong)i]);
                Assert.True(await writer.SubmitAsync(entry, false).WaitAsync(timeout));
            }

            writer.Stop();
            await writer.DrainAsync().WaitAsync(timeout);
        }

        var filters = new QuoteDeletionFilters(3);
        using var reader = Open(filters.Add);
        Assert.Equal(3, filters.Count);
        Assert.True(filters.Paused);
        Assert.False(filters.AllowScan(1, 42, []));
        HashSet<ulong> recovered = new();
        var finished = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var worker = reader.RunAsync(
            _ => Task.CompletedTask,
            entry =>
            {
                filters.Remove(entry);
                recovered.Add(entry.Ids.Single());
                if (recovered.Count == batches)
                    finished.TrySetResult();
            },
            CancellationToken.None);

        await finished.Task.WaitAsync(timeout);
        reader.Stop();
        await worker.WaitAsync(timeout);
        Assert.Equal(0, filters.Count);
        Assert.False(filters.Paused);
        Assert.True(filters.AllowScan(1, 42, []));
        Assert.Equal(Enumerable.Range(1, batches).Select(i => (ulong)i), recovered.OrderBy(id => id));
        Assert.Empty(Directory.EnumerateFiles(_directory, "*.pending"));
    }

    /// <summary>Ensures an untracked deletion prevents scans even when tracked records commit first.</summary>
    [Fact]
    public void DiskOnlyBatchKeepsScansPausedUntilCommitted()
    {
        var filters = new QuoteDeletionFilters(1);
        var first = new QuoteDelete(Guid.NewGuid(), null, 11, [1]);
        var second = new QuoteDelete(Guid.NewGuid(), null, 22, [2]);
        filters.Add(first);
        filters.Add(second);
        filters.Remove(first with { Ids = [1] });
        Assert.Equal(0, filters.Count);
        Assert.False(filters.AllowScan(1, 22, []));
        filters.Remove(second with { Attempts = 2 });
        Assert.True(filters.AllowScan(1, 22, []));
    }

    /// <summary>Reads a prior release journal entry with no scheduling fields and deletes it exactly once.</summary>
    /// <returns>A task verifying compatibility with the original file name and JSON shape.</returns>
    [Fact]
    public async Task LegacyPendingFileReplaysWithoutConversion()
    {
        const string json = """{"Key":"01234567-89ab-cdef-0123-456789abcdef","GuildId":null,"ChannelId":42,"Ids":[8]}""";
        string path = Path.Combine(_directory, "0123456789abcdef0123456789abcdef.pending");
        await File.WriteAllTextAsync(path, json);
        List<QuoteDelete> restored = new();
        using var queue = Open(restored.Add);
        var entry = Assert.Single(restored);
        Assert.Equal(0, entry.Attempts);
        Assert.Equal(8UL, Assert.Single(entry.Ids));

        var committed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        int writes = 0;
        var worker = queue.RunAsync(
            _ =>
            {
                writes++;
                return Task.CompletedTask;
            },
            _ => committed.TrySetResult(),
            CancellationToken.None);

        await committed.Task.WaitAsync(_timeout);
        queue.Stop();
        await worker.WaitAsync(_timeout);
        Assert.Equal(1, writes);
        Assert.False(File.Exists(path));
    }

    /// <summary>
    /// Removes the temporary journal directory and its contents after the test.
    /// </summary>
    public void Dispose() => Directory.Delete(_directory, true);

    /// <summary>
    /// Starts a deletion queue using the temporary test journal.
    /// </summary>
    /// <param name="restore">The callback that receives each restored deletion.</param>
    /// <returns>The started queue, which the test must dispose.</returns>
    private QuoteDeletionQueue Open(Action<QuoteDelete> restore)
    {
        var queue = new QuoteDeletionQueue(_directory, TimeProvider.System);
        queue.Start(restore);
        return queue;
    }
}
