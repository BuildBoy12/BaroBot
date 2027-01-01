// -----------------------------------------------------------------------
// <copyright file="ServiceBehaviorTests.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Tests;

using BaroBot.Database.Domain;
using BaroBot.Database.UserTypes;
using BaroBot.Events;
using BaroBot.Services;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

/// <summary>
/// Exercises command registration scope, collection equality and guild configuration writes.
/// </summary>
public sealed class ServiceBehaviorTests
{
    /// <summary>
    /// Verifies that guild-specific help is isolated and global help is available in every context.
    /// </summary>
    [Fact]
    public void HelpUsesTheRegisteredScope()
    {
        var catalog = new CommandCatalog();
        Assert.Null(catalog.For(100));
        catalog.Publish(100, []);
        Assert.NotNull(catalog.For(100));
        Assert.Null(catalog.For(101));
        Assert.Null(catalog.For(null));
        catalog.Publish(null, []);
        Assert.NotNull(catalog.For(101));
        Assert.NotNull(catalog.For(null));
    }

    /// <summary>
    /// Checks that copies compare equally while changes in order, casing or count are detected.
    /// </summary>
    [Fact]
    public void RentNamesCompareByOrderedContentsAndShareAHash()
    {
        var type = new StringCollectionJsonType<List<string>>();
        var names = new List<string> { "Quiet", "Lobby", "Quiet" };
        var copy = Assert.IsType<List<string>>(type.DeepCopy(names));
        Assert.NotSame(copy, names);
        Assert.True(type.Equals(names, copy));
        Assert.Equal(type.GetHashCode(names), type.GetHashCode(copy));
        Assert.False(type.Equals(names, new List<string> { "Lobby", "Quiet", "Quiet" }));
        Assert.False(type.Equals(names, new List<string> { "quiet", "Lobby", "Quiet" }));
        copy.RemoveAt(0);
        Assert.False(type.Equals(names, copy));
    }

    /// <summary>
    /// Verifies that a configuration upsert modifies only the requested destination on conflict.
    /// </summary>
    /// <param name="destination">The numeric value of the destination setting.</param>
    /// <param name="expected">The expected assignment in the duplicate-key clause.</param>
    [Theory]
    [InlineData((int)DatabaseService.Destination.Archive, "ArchiveCategoryId = :archive")]
    [InlineData((int)DatabaseService.Destination.Logs, "LogChannelId = :log")]
    public void ConflictChangesOnlyTheRequestedDestination(int destination, string expected)
    {
        var sql = DatabaseService.DestinationSql((DatabaseService.Destination)destination);
        Assert.Equal(expected, sql.Split(" ON DUPLICATE KEY UPDATE ")[1]);
    }

    /// <summary>
    /// Verifies that an unsupported destination is rejected before SQL is generated.
    /// </summary>
    [Fact]
    public void UnsupportedDestinationCannotProduceSql() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => DatabaseService.DestinationSql((DatabaseService.Destination)99));

    /// <summary>
    /// Checks simultaneous log and archive updates against a disposable MySQL schema.
    /// </summary>
    /// <returns>A task that completes after verifying both writes and cleaning up the test row.</returns>
    [DisposableMySqlFact]
    public async Task ConcurrentFirstAndSubsequentWritesKeepBothDestinations()
    {
        // This runs only against a separately provisioned disposable MySQL schema.
        var config = new EnvironmentConfig();
        Assert.Equal("barobot_tests", config.DatabaseName);
        var db = new DatabaseService(null!, config, NullLogger<DatabaseService>.Instance);
        ulong guild = (ulong)Random.Shared.NextInt64(1, long.MaxValue);
        await db.StartAsync(CancellationToken.None);
        try
        {
            async Task SetBoth(ulong logId, ulong archiveId)
            {
                await Task.WhenAll(
                    db.SetDestinationAsync(guild, DatabaseService.Destination.Logs, logId),
                    db.SetDestinationAsync(guild, DatabaseService.Destination.Archive, archiveId));
                var rows = await db.FetchAsync<GuildConfig>(c => c.GuildId == guild);
                var saved = Assert.Single(rows);
                Assert.Equal(logId, saved.LogChannelId);
                Assert.Equal(archiveId, saved.ArchiveCategoryId);
                Assert.Equal(new GuildConfig().RentNames.ToArray(), saved.RentNames.ToArray());
            }

            await SetBoth(42, 53);
            await SetBoth(64, 75);
        }
        finally
        {
            try
            {
                var row = await db.FetchOneAsync<GuildConfig>(c => c.GuildId == guild);
                if (row is not null)
                    await db.DeleteAsync(row);
            }
            finally
            {
                await db.StopAsync(CancellationToken.None);
            }
        }
    }

    /// <summary>Verifies that MySQL stores and returns both values for each mapped Boolean property.</summary>
    /// <returns>A task that completes after reading the updated flags in separate sessions and removing the test link.</returns>
    [DisposableMySqlFact]
    public Task BooleanFlagsRoundTripThroughMySql() =>
        WithCategoryAsync(async (database, category) =>
        {
            var link = new SteamLink(category.RoleId, "101", [42], false) { GuildId = category.GuildId };
            await database.SaveAsync(link);
            try
            {
                foreach (bool enabled in new[] { false, true })
                {
                    category.BotOwned = enabled;
                    category.SelfAssignable = !enabled;
                    category.ResolveIpOnQuery = enabled;
                    link.UpdateAutomatically = !enabled;
                    await database.UpdateAsync(category);
                    await database.UpdateAsync(link);

                    var savedCategory = await database.FetchOneAsync<Category>(x => x.Id == category.Id);
                    var savedLink = await database.FetchOneAsync<SteamLink>(x => x.Id == link.Id);
                    Assert.NotNull(savedCategory);
                    Assert.NotNull(savedLink);
                    Assert.Equal(enabled, savedCategory.BotOwned);
                    Assert.Equal(!enabled, savedCategory.SelfAssignable);
                    Assert.Equal(enabled, savedCategory.ResolveIpOnQuery);
                    Assert.Equal(!enabled, savedLink.UpdateAutomatically);
                }
            }
            finally
            {
                await database.DeleteAsync(link);
            }
        });

    /// <summary>Completes an address edit from a stale snapshot after another command removes the row.</summary>
    /// <returns>A task verifying the late update cannot insert a replacement.</returns>
    [DisposableMySqlFact]
    public Task DeletedCategoryCannotBeRecreatedByPendingIpUpdate() =>
        WithCategoryAsync(async (database, original) =>
        {
            await database.DeleteAsync(original);
            Assert.Null(await database.SetAddressAsync(original, "127.0.0.1", false));
            Assert.Null(await database.FetchOneAsync<Category>(x => x.CategoryId == original.CategoryId));
        });

    /// <summary>Races two edits based on the same initial snapshot through the production guild gate.</summary>
    /// <returns>A task verifying both changes commit and the optimistic version advances.</returns>
    [DisposableMySqlFact]
    public Task ConcurrentCategoryUpdatesPreserveIndependentFields() =>
        WithCategoryAsync(async (database, original) =>
        {
            await Task.WhenAll(Edit(true), Edit(false));
            var row = await database.FetchOneAsync<Category>(x => x.Id == original.Id);
            Assert.NotNull(row);
            Assert.Equal("example.org", row.Ip);
            Assert.True(row.ResolveIpOnQuery);
            Assert.Equal(42, row.GameId);
            Assert.True(row.Revision > original.Revision);
            Assert.Null(await database.BeginCleanupAsync(original, "outdated"));
            return;

            async Task Edit(bool address)
            {
                using var lease = await DiscordCreation.EnterGuildAsync(original.GuildId);
                var result = address
                    ? await database.SetAddressAsync(original, "example.org", true)
                    : await database.SetGameAsync(original, 42);
                Assert.NotNull(result);
            }
        });

    /// <summary>Ensures a confirmed cleanup plan survives new sessions and blocks ordinary edits.</summary>
    /// <returns>A task that checks the persisted plan through a fresh database read.</returns>
    [DisposableMySqlFact]
    public Task PendingCleanupBlocksNewEdits() =>
        WithCategoryAsync(async (database, original) =>
        {
            var plan = new CategoryCleanup(original.GuildId, original.CategoryId, original.RoleId, 0, [9]);
            Assert.NotNull(await database.BeginCleanupAsync(original, System.Text.Json.JsonSerializer.Serialize(plan)));
            Assert.Null(await database.SetGameAsync(original, 42));
            Assert.Null(await database.SetAddressAsync(original, "example.org", true));
            var row = await database.FetchOneAsync<Category>(x => x.Id == original.Id);
            Assert.NotNull(row);
            Assert.Equal(plan.RoleId, CategoryCleanup.Read(row).RoleId);
        });

    /// <summary>Verifies that rejoining cancels retention and that an obsolete departure cannot delete new data.</summary>
    /// <returns>A task that exercises marker creation, cancellation and conditional removal in MySQL.</returns>
    [DisposableMySqlFact]
    public Task RetentionConsumesOnlyTheObservedDeparture() =>
        WithCategoryAsync(async (database, original) =>
        {
            ulong guild = original.GuildId;
            await database.PurgeQuoteIndexAsync(guild, null);
            var marker = Assert.Single(await database.DeparturesAsync(CancellationToken.None), x => x.GuildId == guild);
            await database.CompleteDepartureAsync(marker, false, () => false);
            Assert.NotNull(await database.FetchOneAsync<Category>(x => x.Id == original.Id));
            await database.PurgeQuoteIndexAsync(guild, null);
            var current = Assert.Single(await database.DeparturesAsync(CancellationToken.None), x => x.GuildId == guild);
            marker.RecordedTicks = current.RecordedTicks - 1;
            await database.CompleteDepartureAsync(marker, true, () => true);
            Assert.NotNull(await database.FetchOneAsync<Category>(x => x.Id == original.Id));
            await database.CompleteDepartureAsync(current, true, () => true);
            Assert.Null(await database.FetchOneAsync<Category>(x => x.Id == original.Id));
        });

    /// <summary>Checks that unlinking one server preserves the same member’s independent link elsewhere.</summary>
    /// <returns>A task that exercises the production Steam service without contacting Steam or Discord.</returns>
    [DisposableMySqlFact]
    public Task UnlinkOnlyErasesThisGuildsSteamData() =>
        WithCategoryAsync(async (database, original) =>
        {
            ulong member = original.RoleId;
            ulong first = original.GuildId;
            ulong second = first + 1;
            using var cache = new MemoryCache(new MemoryCacheOptions());
            using var service = new SteamLinkService(
                database,
                null!,
                new EnvironmentConfig(),
                new EventDispatcher(),
                cache,
                NullLogger<SteamLinkService>.Instance);
            try
            {
                await database.SaveAsync(new SteamLink(member, "101", [42], true) { GuildId = first });
                await database.SaveAsync(new SteamLink(member, "102", [43], true) { GuildId = second });
                await service.UnlinkAsync(first, member);
                var other = Assert.Single(await database.FetchAsync<SteamLink>(x => x.UserId == member));
                Assert.Equal(second, other.GuildId);
                Assert.True(other.UpdateAutomatically);
            }
            finally
            {
                foreach (var link in await database.FetchAsync<SteamLink>(x => x.UserId == member && (x.GuildId == first || x.GuildId == second)))
                    await database.DeleteAsync(link);
            }
        });

    /// <summary>Exercises the full MySQL insert, idempotent replay and NHibernate projection of a Discord page.</summary>
    /// <returns>A task that completes when all 100 unique messages have been read back and cleaned up.</returns>
    [DisposableMySqlFact]
    public Task QuotePagePersistsAllOneHundredMessages() =>
        WithCategoryAsync(async (database, original) =>
        {
            ulong guild = original.GuildId;
            ulong channel = original.CategoryId;
            long start = Random.Shared.NextInt64(1, long.MaxValue - 100);
            ulong[] ids = Enumerable.Range(0, 100).Select(offset => (ulong)(start + offset)).ToArray();
            try
            {
                await database.StoreQuotePageAsync(guild, channel, ids, CancellationToken.None);
                await database.StoreQuotePageAsync(guild, channel, ids, CancellationToken.None);
                var stored = await database.ReadQuoteIdsAsync(guild, channel, CancellationToken.None);
                Assert.Equal(ids, stored.OrderBy(id => id).ToArray());
                Assert.Empty(await database.ReadQuoteIdsAsync(guild, original.RoleId, CancellationToken.None));
            }
            finally
            {
                await database.PurgeQuoteIndexAsync(guild, channel);
            }
        });

    /// <summary>Provisions a unique category in the isolated integration database and removes it after use.</summary>
    /// <param name="test">The test to run with the live database and detached registration.</param>
    /// <returns>A task that completes when the test and teardown finish.</returns>
    private static async Task WithCategoryAsync(Func<DatabaseService, Category, Task> test)
    {
        var config = new EnvironmentConfig();
        Assert.Equal("barobot_tests", config.DatabaseName);
        var db = new DatabaseService(null!, config, NullLogger<DatabaseService>.Instance);
        var category = new Category
        {
            GuildId = (ulong)Random.Shared.NextInt64(1, long.MaxValue),
            CategoryId = (ulong)Random.Shared.NextInt64(1, long.MaxValue),
            RoleId = (ulong)Random.Shared.NextInt64(1, long.MaxValue),
            Name = Guid.NewGuid().ToString("N"),
            BotOwned = true,
        };

        await db.StartAsync(CancellationToken.None);
        try
        {
            await db.SaveAsync(category);
            await test(db, category);
        }
        finally
        {
            try
            {
                var row = await db.FetchOneAsync<Category>(x => x.Id == category.Id);
                if (row is not null)
                    await db.DeleteAsync(row);
            }
            finally
            {
                await db.StopAsync(CancellationToken.None);
            }
        }
    }
}
