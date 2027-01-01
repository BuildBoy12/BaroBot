// -----------------------------------------------------------------------
// <copyright file="DatabaseService.Steam.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Services;

using BaroBot.Database.Domain;
using NHibernate.Linq;

public sealed partial class DatabaseService
{
    /// <summary>
    /// Queries only the Discord user IDs of members who opted into automatic game roles.
    /// </summary>
    /// <param name="guildId">The ID of the guild whose links to search.</param>
    /// <param name="token">The token that cancels the operation.</param>
    /// <returns>A task that returns the matching IDs, or an empty list if no members opted in.</returns>
    internal async Task<List<ulong>> AutomaticSteamUsersAsync(ulong guildId, CancellationToken token)
    {
        using var session = Sessions.OpenSession();
        return await session.Query<SteamLink>()
            .Where(x => x.GuildId == guildId && x.UpdateAutomatically)
            .Select(x => x.UserId)
            .ToListAsync(token);
    }
}
