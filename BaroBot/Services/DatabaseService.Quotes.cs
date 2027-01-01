// -----------------------------------------------------------------------
// <copyright file="DatabaseService.Quotes.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Services;

using BaroBot.Database.Domain;
using NHibernate;
using NHibernate.Linq;

public sealed partial class DatabaseService
{
    /// <summary>
    /// Reads quotes from the database and handles failed reads by not interpreting them as an empty channel and triggering a full rescan.
    /// </summary>
    /// <param name="guildId">The guild to check against.</param>
    /// <param name="channelId">The ID of the channel in the guild.</param>
    /// <param name="token">The cancellation token.</param>
    /// <returns>A list of message ids.</returns>
    /// <exception cref="InvalidOperationException">Indicates that the database is unavailable.</exception>
    internal async Task<List<ulong>> ReadQuoteIdsAsync(ulong guildId, ulong channelId, CancellationToken token)
    {
        using var session = _sessionFactory?.OpenSession()
            ?? throw new InvalidOperationException("The quote database is unavailable.");

        return await session.Query<QuoteMessage>()
            .Where(m => m.GuildId == guildId && m.ChannelId == channelId)
            .Select(m => m.MessageId)
            .ToListAsync(token);
    }

    /// <summary>
    /// Stores one parameterized MySQL statement and one transaction per Discord page.
    /// Retrying a page after a lost acknowledgement cannot duplicate a message.
    /// </summary>
    /// <param name="guildId">The guild the channel and messages are in.</param>
    /// <param name="channelId">The ID of the channel the messages were sent in.</param>
    /// <param name="ids">The IDs of the messages.</param>
    /// <param name="token">A cancellation token.</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation.</returns>
    /// <exception cref="InvalidOperationException">Indicates the database is unavailable.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Indicates the amount of ids received is invalid.</exception>
    internal Task StoreQuotePageAsync(ulong guildId, ulong channelId, ulong[] ids, CancellationToken token)
    {
        if (_sessionFactory is null)
            throw new InvalidOperationException("The quote database is unavailable.");

        if (ids.Length is < 1 or > 100)
            throw new ArgumentOutOfRangeException(nameof(ids));

        string values = string.Join(", ", Enumerable.Range(0, ids.Length)
            .Select(i => $"(:guild, :channel, :message{i})"));

        return RunTransactionAsync(async session =>
        {
            IQuery query = session.CreateSQLQuery(
                $"INSERT INTO QuoteMessage (GuildId, ChannelId, MessageId) VALUES {values} " +
                "ON DUPLICATE KEY UPDATE MessageId = MessageId");
            query.SetParameter("guild", guildId);
            query.SetParameter("channel", channelId);
            for (int i = 0; i < ids.Length; i++)
                query.SetParameter($"message{i}", ids[i]);

            await query.ExecuteUpdateAsync(token);
        });
    }

    /// <summary>
    /// The gateway supplies both IDs even if the channel and message are uncached.
    /// Discord channel IDs are globally unique. A repeated event affects zero rows.
    /// </summary>
    /// <param name="channelId">The ID of the channel the message was sent in.</param>
    /// <param name="messageIds">The IDs of the affected messages.</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation.</returns>
    /// <exception cref="InvalidOperationException">Indicates the database is unavailable.</exception>
    internal Task RemoveQuoteIdsAsync(ulong channelId, ulong[] messageIds)
    {
        if (messageIds.Length == 0)
            return Task.CompletedTask;

        if (_sessionFactory is null)
            throw new InvalidOperationException("The quote database is unavailable.");

        return RunTransactionAsync(async session =>
        {
            await session.Query<QuoteMessage>()
                .Where(m => m.ChannelId == channelId && messageIds.Contains(m.MessageId))
                .DeleteAsync();
        });
    }

    /// <summary>
    /// Deletes the quote index for a channel or for every channel in a guild.
    /// </summary>
    /// <param name="guildId">The ID of the guild whose quote index to update.</param>
    /// <param name="channelId">The channel ID to purge, or <see langword="null"/> to purge the entire guild.</param>
    /// <returns>A task that completes when the deletion transaction commits.</returns>
    internal Task PurgeQuoteIndexAsync(ulong guildId, ulong? channelId)
    {
        return RunTransactionAsync(async session =>
        {
            var rows = session.Query<QuoteMessage>().Where(m => m.GuildId == guildId);
            if (channelId is { } id)
                rows = rows.Where(m => m.ChannelId == id);

            await rows.DeleteAsync();
            if (channelId is null)
            {
                var marker = session.CreateSQLQuery(
                    "INSERT INTO GuildDeparture (GuildId, RecordedTicks) VALUES (:guild, :ticks) " +
                    "ON DUPLICATE KEY UPDATE RecordedTicks = GREATEST(RecordedTicks, :ticks)");
                marker.SetParameter("guild", guildId);
                marker.SetParameter("ticks", DateTime.UtcNow.Ticks);
                await marker.ExecuteUpdateAsync();
            }
        });
    }
}
