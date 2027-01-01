// -----------------------------------------------------------------------
// <copyright file="DatabaseService.Indexes.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Services;

using System.Data.Common;
using MySql.Data.MySqlClient;

public sealed partial class DatabaseService
{
    /// <summary>Rejects a schema that could duplicate registrations or overwrite another member’s configuration.</summary>
    /// <param name="indexes">The table, uniqueness flag and ordered full columns of each index.</param>
    /// <exception cref="InvalidOperationException">A required key is missing or a conflicting unique key remains.</exception>
    internal static void VerifyIndexes(IEnumerable<string> indexes)
    {
        var actual = new HashSet<string>(indexes, StringComparer.OrdinalIgnoreCase);
        string[] required =
        [
            "GuildConfig/U/GuildId",
            "Category/U/CategoryId",
            "Category/U/RoleId",
            "QuoteMessage/U/MessageId",
            "GuildDeparture/U/GuildId",
        ];

        var missing = required.Where(key => !actual.Contains(key)).ToList();
        if (!actual.Contains("Category/U/GuildId,Name") && !actual.Contains("Category/U/Name,GuildId"))
            missing.Add("Category/U/GuildId,Name");
        if (!actual.Contains("SteamLink/U/GuildId,UserId") && !actual.Contains("SteamLink/U/UserId,GuildId"))
            missing.Add("SteamLink/U/GuildId,UserId");
        if (!actual.Contains("QuoteMessage/I/GuildId,ChannelId") &&
            !actual.Any(key => key.StartsWith("QuoteMessage/I/GuildId,ChannelId,", StringComparison.OrdinalIgnoreCase)))
            missing.Add("QuoteMessage/I/GuildId,ChannelId");

        // Every unique key can redirect an INSERT to the duplicate-key branch, even an invisible index.
        const string quoteKey = "QuoteMessage/U/";
        if (actual.Any(key => key.StartsWith(quoteKey, StringComparison.OrdinalIgnoreCase) &&
            !key[quoteKey.Length..].Split(',').Contains("MessageId", StringComparer.OrdinalIgnoreCase)))
            throw new InvalidOperationException("Every unique QuoteMessage key must include the full MessageId column.");

        if (actual.Contains("SteamLink/U/UserId") || actual.Contains("Category/U/Name"))
            throw new InvalidOperationException("Incompatible unique key. Check legacy global indexes before startup.");

        if (missing.Count > 0)
            throw new InvalidOperationException($"Missing database indexes: {string.Join(", ", missing)}. Review database-upgrade.");
    }

    /// <summary>Reads visible lookup indexes and every enforced unique key in the active MySQL database after schema validation.</summary>
    /// <param name="connectionString">The same connection settings used by NHibernate.</param>
    /// <param name="token">The host startup cancellation token.</param>
    /// <returns>A task that completes after all required index shapes are confirmed.</returns>
    private static async Task VerifyDatabaseAsync(string connectionString, CancellationToken token)
    {
        using DbConnection connection = new MySqlConnection(connectionString);
        await connection.OpenAsync(token);
        using var command = connection.CreateCommand();
        command.CommandText =
            "SELECT TABLE_NAME, NON_UNIQUE, GROUP_CONCAT(CASE WHEN SUB_PART IS NULL AND COLUMN_NAME IS NOT NULL " +
            "THEN COLUMN_NAME ELSE '#' END ORDER BY SEQ_IN_INDEX) " +
            "FROM information_schema.STATISTICS WHERE TABLE_SCHEMA = DATABASE() " +
            "AND (IS_VISIBLE = 'YES' OR NON_UNIQUE = 0) " +
            "AND TABLE_NAME IN ('Category','GuildConfig','GuildDeparture','QuoteMessage','SteamLink') " +
            "GROUP BY TABLE_NAME, INDEX_NAME, NON_UNIQUE";
        using var reader = await command.ExecuteReaderAsync(token);
        List<string> indexes = new();
        while (await reader.ReadAsync(token))
        {
            string kind = Convert.ToInt32(reader.GetValue(1)) == 0 ? "U" : "I";
            indexes.Add($"{reader.GetString(0)}/{kind}/{reader.GetString(2)}");
        }

        VerifyIndexes(indexes);
    }
}
