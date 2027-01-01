// -----------------------------------------------------------------------
// <copyright file="QuoteDeletionQueue.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Services;

using System.Text.Json;
using System.Threading.Channels;
using Microsoft.Extensions.Logging;

/// <summary>
/// Journals pending quote deletions and retries failed writes without delaying unrelated channels.
/// </summary>
/// <param name="directory">The directory reserved for this instance’s journal and writer lock.</param>
/// <param name="clock">The UTC time source for persisted retry deadlines.</param>
/// <param name="highWater">The backlog at which new quote scans pause while deletions continue.</param>
/// <param name="logger">The host logger for structured operational events.</param>
internal sealed class QuoteDeletionQueue(
    string directory,
    TimeProvider clock,
    int highWater = 2048,
    ILogger? logger = null) : IDisposable
{
    private const int WriterCapacity = 128;
    private const int MaxWaiters = 64;
    private readonly Channel<QuoteDelete> _incoming = Channel.CreateBounded<QuoteDelete>(
        new BoundedChannelOptions(WriterCapacity) { SingleReader = true });

    private readonly Channel<bool> _signals = Channel.CreateBounded<bool>(1);
    private readonly CancellationTokenSource _stopping = new();
    private readonly Lock _sync = new();
    private readonly Dictionary<Guid, TaskCompletionSource<bool>> _waiters = new();
    private FileStream? _lease;
    private Task _journal = Task.CompletedTask;
    private int _outstanding;
    private int _disposed;

    /// <summary>
    /// Gets the absolute path of the quote journal under the configured state directory.
    /// </summary>
    internal static string DefaultDirectory
    {
        get
        {
            string? root = Environment.GetEnvironmentVariable("BAROBOT_STATE_DIR");
            if (string.IsNullOrWhiteSpace(root))
                root = Path.Combine(Environment.CurrentDirectory, ".barobot-state");

            return Path.GetFullPath(Path.Combine(root, "quote-deletes"));
        }
    }

    /// <summary>
    /// Gets a value indicating whether the outstanding deletion count has reached the scan pause threshold.
    /// </summary>
    internal bool Full => Volatile.Read(ref _outstanding) >= highWater;

    /// <summary>
    /// Releases the journal lock and shutdown token source.
    /// </summary>
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
            return;

        Stop();
        _lease?.Dispose();
        _stopping.Dispose();
    }

    /// <summary>
    /// Calculates how long to wait before retrying a failed deletion.
    /// </summary>
    /// <param name="attempt">The number of consecutive failed attempts, starting at one.</param>
    /// <returns>An exponential delay starting at one second and capped at one minute.</returns>
    internal static TimeSpan Backoff(int attempt) =>
        TimeSpan.FromSeconds(Math.Min(60, 1 << Math.Clamp(attempt - 1, 0, 6)));

    /// <summary>
    /// Acquires exclusive access to the journal and restores pending deletions before indexing starts.
    /// </summary>
    /// <param name="restore">The callback that reinstates each pending deletion in the cache filters.</param>
    /// <exception cref="IOException">The journal cannot be opened or another process holds the writer lock.</exception>
    /// <exception cref="JsonException">A pending file is malformed or lacks a required field.</exception>
    /// <exception cref="InvalidDataException">
    /// An entry is invalid or has an unexpected filename.
    /// </exception>
    internal void Start(Action<QuoteDelete> restore)
    {
        Directory.CreateDirectory(directory);
        _lease = new FileStream(Path.Combine(directory, "writer.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);

        // Validate every file before any worker can mutate the database. Restore filters incrementally.
        foreach (string path in Directory.EnumerateFiles(directory, "*.pending"))
        {
            restore(Read(path));
            _outstanding++;
        }

        if (_outstanding > 0)
        {
            logger?.LogInformation("Recovered {PendingBatches} pending quote deletions.", _outstanding);
            _signals.Writer.TryWrite(true);
        }

        _journal = JournalAsync();
    }

    /// <summary>Queues a deletion with asynchronous backpressure only when the disk writer is saturated.</summary>
    /// <param name="entry">The validated IDs to remove or purge.</param>
    /// <param name="waitForCommit">Whether to wait for the first database result on behalf of a command.</param>
    /// <returns>True if accepted or committed as requested. A failed acknowledgment never cancels a saved deletion.</returns>
    internal async Task<bool> SubmitAsync(QuoteDelete entry, bool waitForCommit)
    {
        entry.Validate();
        TaskCompletionSource<bool>? result = null;
        if (waitForCommit)
        {
            lock (_sync)
            {
                if (_waiters.Count < MaxWaiters)
                {
                    result = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                    _waiters.Add(entry.Key, result);
                }
            }
        }

        if (Interlocked.Increment(ref _outstanding) == highWater)
            logger?.LogWarning("Quote backlog reached {HighWater} batches. New scans are paused.", highWater);

        try
        {
            await _incoming.Writer.WriteAsync(entry);
        }
        catch (ChannelClosedException)
        {
            Interlocked.Decrement(ref _outstanding);
            Notify(entry.Key, false);
            logger?.LogError("Deletion {DeletionId} arrived after the journal closed.", entry.Key);
            return false;
        }

        return !waitForCommit || (result is not null && await result.Task);
    }

    /// <summary>Streams the durable backlog in passes without retaining a list of file paths or delayed work.</summary>
    /// <param name="delete">Deletes the specified rows in an idempotent database transaction.</param>
    /// <param name="committed">Releases the cache filter after both the commit and file removal succeed.</param>
    /// <param name="token">Stops the consumer while preserving all uncommitted files.</param>
    /// <param name="writing">Checks whether a page for the affected channel or guild is still being written.</param>
    /// <returns>A task representing the lifetime of the single database consumer.</returns>
    internal async Task RunAsync(
        Func<QuoteDelete, Task> delete,
        Action<QuoteDelete> committed,
        CancellationToken token,
        Func<QuoteDelete, bool>? writing = null)
    {
        TimeSpan delay = Timeout.InfiniteTimeSpan;
        while (!token.IsCancellationRequested)
        {
            using var wake = CancellationTokenSource.CreateLinkedTokenSource(token);
            wake.CancelAfter(delay);
            try
            {
                if (!await _signals.Reader.WaitToReadAsync(wake.Token))
                    return;
            }
            catch (OperationCanceledException) when (!token.IsCancellationRequested)
            {
                // A delayed retry is due even if there have been no new writes.
            }

            _signals.Reader.TryRead(out _);
            DateTimeOffset next = DateTimeOffset.MaxValue;
            foreach (string path in Directory.EnumerateFiles(directory, "*.pending"))
            {
                token.ThrowIfCancellationRequested();
                QuoteDelete entry = Read(path);
                DateTimeOffset now = clock.GetUtcNow();
                if (entry.RetryAt > now && entry.RetryAt <= now.AddMinutes(1))
                {
                    if (entry.RetryAt < next)
                        next = entry.RetryAt;

                    continue;
                }

                if (writing?.Invoke(entry) == true)
                {
                    if (now.AddMilliseconds(100) < next)
                        next = now.AddMilliseconds(100);

                    continue;
                }

                try
                {
                    await delete(entry);
                    File.Delete(path);
                }
                catch (Exception error) when (!token.IsCancellationRequested)
                {
                    Notify(entry.Key, false);
                    DateTimeOffset due = await RetryAsync(entry, error);
                    if (due < next)
                        next = due;

                    continue;
                }

                committed(entry);
                Interlocked.Decrement(ref _outstanding);
                Notify(entry.Key, true);
            }

            delay = next == DateTimeOffset.MaxValue
                ? Timeout.InfiniteTimeSpan
                : TimeSpan.FromMilliseconds(Math.Clamp((next - clock.GetUtcNow()).TotalMilliseconds, 1, 60000));
        }
    }

    /// <summary>Closes admission and releases commands awaiting database acknowledgments.</summary>
    internal void Stop()
    {
        _incoming.Writer.TryComplete();
        _stopping.Cancel();
        lock (_sync)
        {
            foreach (var result in _waiters.Values)
                result.TrySetResult(false);

            _waiters.Clear();
        }
    }

    /// <summary>Waits for admitted events to reach durable storage before shutdown.</summary>
    /// <returns>The journal writer task, including any shutdown write failure.</returns>
    internal Task DrainAsync() => _journal;

    /// <summary>Reads and validates one committed journal file before it can affect any database rows.</summary>
    /// <param name="path">The absolute path of the committed record.</param>
    /// <returns>The validated record matching the file name.</returns>
    /// <exception cref="InvalidDataException">The record, file name or scope is invalid.</exception>
    /// <exception cref="JsonException">A file contains malformed JSON or lacks required fields.</exception>
    private static QuoteDelete Read(string path)
    {
        using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        if (file.Length > 65536)
            throw new InvalidDataException("Oversized quote journal record. Inspect the state directory.");

        var entry = JsonSerializer.Deserialize<QuoteDelete>(file)
            ?? throw new InvalidDataException("Empty quote journal record.");
        entry.Validate();
        if (Path.GetFileName(path) != $"{entry.Key:N}.pending")
            throw new InvalidDataException("Unexpected deletion journal name.");

        return entry;
    }

    /// <summary>Completes a waiting command once without retaining a callback for ordinary gateway events.</summary>
    /// <param name="key">The durable identifier of the deletion.</param>
    /// <param name="success">Whether the first attempt was acknowledged.</param>
    private void Notify(Guid key, bool success)
    {
        lock (_sync)
        {
            if (_waiters.Remove(key, out var result))
                result.TrySetResult(success);
        }
    }

    /// <summary>Writes events independently of database availability and coalesces wake notifications.</summary>
    /// <returns>A task that completes when the writer has published all accepted records.</returns>
    private async Task JournalAsync()
    {
        try
        {
            await foreach (var entry in _incoming.Reader.ReadAllAsync())
            {
                int failures = 0;
                while (true)
                {
                    try
                    {
                        await PersistAsync(entry, false);
                        break;
                    }
                    catch (Exception error) when (error is IOException or UnauthorizedAccessException)
                    {
                        Notify(entry.Key, false);
                        logger?.LogError(error, "Unable to journal {DeletionId}. Check state storage immediately.", entry.Key);
                        if (_stopping.IsCancellationRequested)
                            throw;

                        try
                        {
                            await Task.Delay(Backoff(++failures), _stopping.Token);
                        }
                        catch (OperationCanceledException) when (_stopping.IsCancellationRequested)
                        {
                            // Make a final write attempt when shutdown interrupts the retry delay.
                        }
                    }
                }

                _signals.Writer.TryWrite(true);
            }
        }
        catch (Exception failure)
        {
            _incoming.Writer.TryComplete(failure);
            _signals.Writer.TryComplete(failure);
            throw;
        }
        finally
        {
            _signals.Writer.TryComplete();
        }
    }

    /// <summary>Persists the retry schedule without consuming a memory slot for every failed batch.</summary>
    /// <param name="entry">The durable record that failed to commit or could not be removed.</param>
    /// <param name="error">The failure that triggered the retry.</param>
    /// <returns>The earliest UTC time at which the consumer should revisit the record.</returns>
    private async Task<DateTimeOffset> RetryAsync(QuoteDelete entry, Exception error)
    {
        int attempt = Math.Min(entry.Attempts, int.MaxValue - 1) + 1;
        var due = clock.GetUtcNow() + Backoff(attempt);
        if (attempt <= 3 || attempt % 10 == 0)
        {
            logger?.LogWarning(
                LogDiagnostics.Sanitize(error),
                "Quote cleanup {DeletionId} failed on attempt {Attempt}. Retrying at {RetryAt}.",
                entry.Key,
                attempt,
                due);
        }

        try
        {
            await PersistAsync(entry with { Attempts = attempt, RetryAt = due }, true);
        }
        catch (Exception storageError) when (storageError is IOException or UnauthorizedAccessException)
        {
            // The previous record stays intact if the atomic replacement fails.
            logger?.LogError(storageError, "Could not update retry time for {DeletionId}.", entry.Key);
        }

        return due;
    }

    /// <summary>Flushes a temporary record and atomically publishes it in the same directory.</summary>
    /// <param name="entry">The validated deletion to serialize.</param>
    /// <param name="replace">Whether an existing durable record is being rescheduled.</param>
    /// <returns>A task that completes after the atomic rename.</returns>
    private async Task PersistAsync(QuoteDelete entry, bool replace)
    {
        string path = Path.Combine(directory, $"{entry.Key:N}.pending");
        await using (var file = new FileStream(
            path + ".tmp",
            FileMode.Create,
            FileAccess.Write,
            FileShare.None,
            4096,
            FileOptions.Asynchronous | FileOptions.WriteThrough))
        {
            await JsonSerializer.SerializeAsync(file, entry);
            await file.FlushAsync();
        }

        File.Move(path + ".tmp", path, replace);
    }
}
