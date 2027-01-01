// -----------------------------------------------------------------------
// <copyright file="DatabaseService.Retention.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Services;

using BaroBot.Database.Domain;
using NHibernate.Linq;

public sealed partial class DatabaseService
{
    /// <summary>Reads the guilds with a recorded departure, including those within their grace period.</summary>
    /// <param name="token">The worker cancellation token.</param>
    /// <returns>A task returning the current departure markers.</returns>
    internal async Task<List<GuildDeparture>> DeparturesAsync(CancellationToken token)
    {
        using var session = Sessions.OpenSession();
        return await session.Query<GuildDeparture>().ToListAsync(token);
    }

    /// <summary>Consumes the exact departure observed by the worker and optionally purges guild rows atomically.</summary>
    /// <param name="marker">The observed guild and timestamp, protecting newer departures.</param>
    /// <param name="purge">Whether the grace period expired and absence was independently verified.</param>
    /// <param name="stillAbsent">A final membership check before touching guild data.</param>
    /// <returns>A task that completes after the marker and any associated rows commit together.</returns>
    internal Task CompleteDepartureAsync(GuildDeparture marker, bool purge, Func<bool> stillAbsent) =>
        RunTransactionAsync(async session =>
        {
            ulong id = marker.GuildId;
            int claimed = await session.Query<GuildDeparture>()
                .Where(x => x.GuildId == id && x.RecordedTicks == marker.RecordedTicks).DeleteAsync();
            if (claimed == 0 || !purge)
                return;

            if (!stillAbsent())
                throw new InvalidOperationException("The guild departure is no longer confirmed.");

            await session.Query<QuoteMessage>().Where(x => x.GuildId == id).DeleteAsync();
            await session.Query<RentedChannel>().Where(x => x.GuildId == id).DeleteAsync();
            await session.Query<RentGenerator>().Where(x => x.GuildId == id).DeleteAsync();
            await session.Query<SteamLink>().Where(x => x.GuildId == id).DeleteAsync();
            await session.Query<Category>().Where(x => x.GuildId == id).DeleteAsync();
            await session.Query<GuildConfig>().Where(x => x.GuildId == id).DeleteAsync();
            if (!stillAbsent())
                throw new InvalidOperationException("Guild membership changed during retention cleanup.");
        });
}
