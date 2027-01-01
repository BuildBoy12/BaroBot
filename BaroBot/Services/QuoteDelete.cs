// -----------------------------------------------------------------------
// <copyright file="QuoteDelete.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Services;

using System.Text.Json.Serialization;

/// <summary>
/// Identifies a replayable deletion of individual quotes, a channel index or a guild index.
/// </summary>
/// <param name="Key">The unique key used to name this journal entry.</param>
/// <param name="GuildId">The guild to purge, or <see langword="null"/> when deleting individual messages.</param>
/// <param name="ChannelId">The channel to update, or zero for a guild-wide purge.</param>
/// <param name="Ids">The message IDs to remove, or an empty array for a purge.</param>
internal sealed record QuoteDelete(
    [property: JsonRequired] Guid Key,
    [property: JsonRequired] ulong? GuildId,
    [property: JsonRequired] ulong ChannelId,
    [property: JsonRequired] ulong[] Ids)
{
    /// <summary>
    /// Gets the number of consecutive failed database or journal cleanup attempts.
    /// </summary>
    public int Attempts { get; init; }

    /// <summary>
    /// Gets the earliest UTC retry time. Journal entries without this value are eligible immediately.
    /// </summary>
    public DateTimeOffset RetryAt { get; init; }

    /// <summary>
    /// Checks whether indexing can proceed and adds pending message deletions to the scan exclusions.
    /// </summary>
    /// <param name="guild">The ID of the guild being indexed.</param>
    /// <param name="channel">The ID of the channel being indexed.</param>
    /// <param name="excluded">The set that receives message IDs awaiting deletion.</param>
    /// <returns><see langword="false"/> if a pending purge covers this channel, otherwise <see langword="true"/>.</returns>
    internal bool AllowScan(ulong guild, ulong channel, HashSet<ulong> excluded)
    {
        if (GuildId is ulong target)
            return target != guild || (ChannelId != 0 && ChannelId != channel);

        if (ChannelId == channel)
            excluded.UnionWith(Ids);

        return true;
    }

    /// <summary>
    /// Checks that the journal entry identifies exactly one supported kind of deletion.
    /// </summary>
    /// <exception cref="InvalidDataException">
    /// The key is empty, the retry count is negative, or the guild, channel and message IDs describe an invalid operation.
    /// </exception>
    internal void Validate()
    {
        bool valid = GuildId.HasValue
            ? GuildId.Value > 0 && Ids is { Length: 0 }
            : ChannelId != 0 && Ids is { Length: > 0 } && Ids.All(id => id != 0);

        if (!valid || Key == Guid.Empty || Attempts < 0)
            throw new InvalidDataException("Invalid quote deletion. Inspect the local journal before starting.");
    }
}
