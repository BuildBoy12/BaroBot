// -----------------------------------------------------------------------
// <copyright file="DatabaseService.Rentals.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Services;

using BaroBot.Database.Domain;
using NHibernate.Linq;

public partial class DatabaseService
{
    /// <summary>
    /// Removes all rental and rent generator records associated with a voice channel
    /// from the database within a single transaction.
    /// </summary>
    /// <param name="guildId">The ID of the guild containing the voice channel.</param>
    /// <param name="channelId">The ID of the voice channel whose records should be removed.</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation.</returns>
    internal Task ForgetVoiceChannelAsync(ulong guildId, ulong channelId) =>
        RunTransactionAsync(async session =>
        {
            await session.Query<RentedChannel>().Where(x => x.GuildId == guildId && x.ChannelId == channelId).DeleteAsync();
            await session.Query<RentGenerator>().Where(x => x.GuildId == guildId && x.ChannelId == channelId).DeleteAsync();
        });
}