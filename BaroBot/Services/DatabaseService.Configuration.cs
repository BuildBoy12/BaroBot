// -----------------------------------------------------------------------
// <copyright file="DatabaseService.Configuration.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Services;

using System.Text.Json;
using BaroBot.Database.Domain;

public sealed partial class DatabaseService
{
    /// <summary>
    /// Identifies the guild setting updated by a configuration command.
    /// </summary>
    internal enum Destination
    {
        /// <summary>Routes moderation messages to the log channel.</summary>
        Logs,

        /// <summary>Identifies the category used for archived channels.</summary>
        Archive,
    }

    /// <summary>
    /// Builds an upsert that changes only the selected destination on a duplicate guild key.
    /// </summary>
    /// <param name="destination">The configuration field to update.</param>
    /// <returns>A parameterized MySQL statement for inserting or updating the guild configuration.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The specified destination is unsupported.</exception>
    internal static string DestinationSql(Destination destination)
    {
        string assignment = destination switch
        {
            Destination.Logs => "LogChannelId = :log",
            Destination.Archive => "ArchiveCategoryId = :archive",
            _ => throw new ArgumentOutOfRangeException(nameof(destination)),
        };

        return "INSERT INTO GuildConfig (Id, GuildId, LogChannelId, ArchiveCategoryId, RentNames) " +
               "VALUES (:id, :guild, :log, :archive, :names) ON DUPLICATE KEY UPDATE " + assignment;
    }

    /// <summary>
    /// Creates a guild configuration or updates one destination while preserving all other settings.
    /// </summary>
    /// <param name="guildId">The ID of the guild to configure.</param>
    /// <param name="destination">The setting that receives the channel ID.</param>
    /// <param name="channelId">The ID of the log channel or archive category.</param>
    /// <returns>A task that completes when the configuration transaction commits.</returns>
    internal Task SetDestinationAsync(ulong guildId, Destination destination, ulong channelId)
    {
        var sql = DestinationSql(destination);
        var names = JsonSerializer.Serialize(new GuildConfig().RentNames);
        Guid id = Guid.NewGuid();
        return RunTransactionAsync(async session =>
        {
            var query = session.CreateSQLQuery(sql);
            query.SetParameter("id", id);
            query.SetParameter("guild", guildId);
            query.SetParameter("log", destination == Destination.Logs ? channelId : 0UL);
            query.SetParameter("archive", destination == Destination.Archive ? channelId : 0UL);
            query.SetParameter("names", names);
            await query.ExecuteUpdateAsync();
        });
    }
}
