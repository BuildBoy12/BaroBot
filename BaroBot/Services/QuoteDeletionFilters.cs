// -----------------------------------------------------------------------
// <copyright file="QuoteDeletionFilters.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Services;

/// <summary>Limits the deletion IDs held in memory while keeping cold scans safe during journal replay.</summary>
/// <param name="capacity">Maximum number of batches with individual in-memory filters.</param>
internal sealed class QuoteDeletionFilters(int capacity)
{
    private readonly Dictionary<Guid, QuoteDelete> _tracked = new();
    private long _overflow;

    /// <summary>Gets the number of individual batches retained in memory.</summary>
    internal int Count => _tracked.Count;

    /// <summary>Gets a value indicating whether any disk-only batches still prevent safe quote reads.</summary>
    internal bool Paused => _overflow != 0 || _tracked.Count >= capacity;

    /// <summary>Registers one batch before a scan can see its affected rows.</summary>
    /// <param name="entry">The new submission or recovered record.</param>
    internal void Add(QuoteDelete entry)
    {
        if (_tracked.Count < capacity)
            _tracked.Add(entry.Key, entry);
        else
            _overflow++;
    }

    /// <summary>Removes an exclusion by durable ID even when the worker deserialized a new record instance.</summary>
    /// <param name="entry">The record removed from disk following a successful transaction.</param>
    internal void Remove(QuoteDelete entry)
    {
        if (!_tracked.Remove(entry.Key))
            _overflow--;
    }

    /// <summary>Seeds the excluded IDs for a scan or refuses it when a pending purge covers the channel.</summary>
    /// <param name="guildId">The guild containing the channel.</param>
    /// <param name="channelId">The channel being indexed.</param>
    /// <param name="excluded">The set that receives IDs pending database deletion.</param>
    /// <returns>True when a scan can proceed without exposing a pending deletion.</returns>
    internal bool AllowScan(ulong guildId, ulong channelId, HashSet<ulong> excluded) =>
        !Paused && _tracked.Values.All(entry => entry.AllowScan(guildId, channelId, excluded));
}
