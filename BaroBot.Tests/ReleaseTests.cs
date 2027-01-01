// -----------------------------------------------------------------------
// <copyright file="ReleaseTests.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Tests;

using System.Text.Json;
using BaroBot.API;
using BaroBot.Commands.RandomQuoteCommands;
using BaroBot.Database.Domain;
using BaroBot.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

/// <summary>
/// Covers database settings, Steam refreshes, role safety and quote selection.
/// </summary>
public class ReleaseTests
{
    /// <summary>
    /// Checks the default MySQL port and valid explicit values.
    /// </summary>
    /// <param name="input">The configured port text.</param>
    /// <param name="expected">The expected numeric port.</param>
    [Theory]
    [InlineData(null, 3306)]
    [InlineData("", 3306)]
    [InlineData("3307", 3307)]
    [InlineData("65535", 65535)]
    public void PortDefaultsAndOverrides(string? input, int expected)
        => Assert.Equal((uint)expected, DatabaseService.ParsePort(input));

    /// <summary>
    /// Verifies that an invalid database port is rejected during configuration.
    /// </summary>
    /// <param name="input">The invalid port text.</param>
    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("65536")]
    [InlineData("wrong")]
    public void InvalidPortStopsStartup(string input)
        => Assert.Throws<InvalidOperationException>(() => DatabaseService.ParsePort(input));

    /// <summary>
    /// Verifies that reads and writes fail when the database service is unavailable.
    /// </summary>
    /// <returns>A task that completes after verifying the expected exceptions.</returns>
    [Fact]
    public async Task DatabaseUnavailableIsDifferentFromAnEmptyQuery()
    {
        // These calls must fail before either dependency is used.
        var db = new DatabaseService(null!, null!, NullLogger<DatabaseService>.Instance);
        await Assert.ThrowsAsync<InvalidOperationException>(db.FetchAsync<Category>);
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.FetchOneAsync<Category>(x => x.GuildId == 1));
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveAsync(new Category()));
    }

    /// <summary>
    /// Checks that rejected game lists leave the previous snapshot and timestamp intact.
    /// </summary>
    [Fact]
    public void FailedRefreshPreservesSnapshotAndTime()
    {
        var previous = new List<int> { 11, 55 };
        var link = new SteamLink { KnownGames = previous, LastQueried = 123 };
        Assert.False(SteamLinkService.AcceptRefresh(link, null, 456));
        Assert.False(SteamLinkService.AcceptRefresh(link, new List<int>(), 456));
        Assert.False(SteamLinkService.AcceptRefresh(link, new List<int> { 11, 11 }, 456));
        Assert.Same(previous, link.KnownGames);
        Assert.Equal(123L, link.LastQueried);
    }

    /// <summary>
    /// Checks that malformed or incomplete Steam responses are rejected.
    /// </summary>
    /// <param name="json">The JSON response to pass to the Steam parser.</param>
    [Theory]
    [InlineData("{}")]
    [InlineData("{\"response\":{}}")]
    [InlineData("{\"response\":{\"game_count\":0,\"games\":[]}}")]
    [InlineData("{\"response\":{\"game_count\":2,\"games\":[{\"appid\":42}]}}")]
    [InlineData("{\"response\":{\"game_count\":1,\"games\":[{}]}}")]
    public void UnusableApiResponseStopsSync(string json)
    {
        using var doc = JsonDocument.Parse(json);
        Assert.Null(SteamLinkService.ParseGames(doc.RootElement));
    }

    /// <summary>
    /// Checks the exact expiration boundary and rejects future refresh timestamps.
    /// </summary>
    [Fact]
    public void SuccessfulRefreshExpiresAtFifteenMinutes()
    {
        using var doc = JsonDocument.Parse("""{"response":{"game_count":1,"games":[{"appid":42}]}}""");
        var link = new SteamLink();
        const long t = 100;
        Assert.True(SteamLinkService.AcceptRefresh(link, SteamLinkService.ParseGames(doc.RootElement), t));
        Assert.Equal(42, Assert.Single(link.KnownGames!));
        Assert.True(SteamLinkService.Fresh(link, t + TimeSpan.FromMinutes(15).Ticks - 1));
        Assert.False(SteamLinkService.Fresh(link, t + TimeSpan.FromMinutes(15).Ticks));
        Assert.False(SteamLinkService.Fresh(link, t - 1));
    }

    /// <summary>
    /// Checks the approval, permission and hierarchy requirements for game roles.
    /// </summary>
    [Fact]
    public void AssignmentRequiresExplicitApprovalAndAnUnprivilegedLowerRole()
    {
        Assert.False(new Category().BotOwned);
        Assert.False(new Category().SelfAssignable);
        Assert.False(GameRolePolicy.SafeRole(false, false, false, 0, 2, 3));
        Assert.False(GameRolePolicy.SafeRole(true, true, false, 0, 2, 3));
        Assert.False(GameRolePolicy.SafeRole(true, false, true, 0, 2, 3));
        Assert.False(GameRolePolicy.SafeRole(true, false, false, 8, 2, 3));
        Assert.False(GameRolePolicy.SafeRole(true, false, false, 0, 3, 3));
        Assert.True(GameRolePolicy.SafeRole(true, false, false, 0, 2, 3));
    }

    /// <summary>
    /// Distinguishes channel joins, leaves and moves from changes within the same room.
    /// </summary>
    [Fact]
    public void SameChannelVoiceUpdateDoesNothing()
    {
        Assert.False(RentGeneratorService.ChangedChannel(21, 21));
        Assert.False(RentGeneratorService.ChangedChannel(null, null));
        Assert.True(RentGeneratorService.ChangedChannel(null, 21));
        Assert.True(RentGeneratorService.ChangedChannel(21, null));
        Assert.True(RentGeneratorService.ChangedChannel(21, 22));
    }

    /// <summary>
    /// Verifies that truncating an embed description preserves UTF-16 surrogate pairs.
    /// </summary>
    [Fact]
    public void LogLimitRespectsSurrogatePairs()
    {
        var content = new string('x', 4094) + "🛠" + new string('y', 50);
        string result = MessageLoggingService.Fit(content);
        Assert.Equal(new string('x', 4094) + "…", result);
        Assert.Equal(4096, MessageLoggingService.Fit(new string('x', 4200)).Length);
    }

    /// <summary>
    /// Verifies that removing cached IDs preserves previously published arrays.
    /// </summary>
    [Fact]
    public void DeletionDoesNotModifyArraysAlreadyGivenToCommands()
    {
        ulong[] source = [10, 20, 30, 40];
        var kept = MessageCachingService.Exclude(source, [10, 30, 50]);
        Assert.Equal(new ulong[] { 20, 40 }, kept);
        Assert.Equal(new ulong[] { 10, 20, 30, 40 }, source);
        Assert.Same(kept, MessageCachingService.Exclude(kept, [30]));
        Assert.Empty(MessageCachingService.Exclude(new ulong[] { 20 }, [20]));
    }

    /// <summary>
    /// Checks every offset across uneven message pools and rejects the first out-of-range offset.
    /// </summary>
    [Fact]
    public void EveryOffsetMapsToExactlyOneMessage()
    {
        ulong[][] pools = [
            Enumerable.Range(1, 60000).Select(i => (ulong)i).ToArray(), [],
            Enumerable.Range(60001, 15000).Select(i => (ulong)i).ToArray(),
            Enumerable.Range(75001, 5000).Select(i => (ulong)i).ToArray(),
        ];

        for (int i = 0; i < 80000; i++)
        {
            var (index, id) = RandomQuote.SelectMessage(pools, i);
            Assert.Equal((ulong)i + 1, id);
            Assert.Equal(i < 60000 ? 0 : i < 75000 ? 2 : 3, index);
        }

        Assert.Throws<ArgumentOutOfRangeException>(() => RandomQuote.SelectMessage(pools, 80000));
    }
}
