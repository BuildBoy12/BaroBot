// -----------------------------------------------------------------------
// <copyright file="OperationalTests.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Tests;

using System.Text.Json;
using BaroBot.API;
using BaroBot.Database.Domain;
using BaroBot.Services;
using Discord;
using Microsoft.Extensions.Logging;
using Xunit;

/// <summary>Exercises recovery, permission, retention and schema safeguards without a live gateway.</summary>
public sealed class OperationalTests
{
    /// <summary>Replays a persisted operation after the role step fails and the original parent is gone.</summary>
    /// <returns>A task that verifies the final commit happens only after successful reconciliation.</returns>
    [Fact]
    public async Task InterruptedCategoryDeletionCanResume()
    {
        var plan = new CategoryCleanup(1, 2, 3, 0, [4, 5]);
        var row = new Category
        {
            GuildId = 1,
            CategoryId = 2,
            RoleId = 3,
            BotOwned = true,
            PendingAction = JsonSerializer.Serialize(plan),
        };

        HashSet<ulong> live = [2, 3, 4, 5];
        int commits = 0;
        Task Run(bool fail) => CategoryCleanup.Read(row).RunAsync(
            id =>
            {
                live.Remove(id);
                return Task.CompletedTask;
            },
            () =>
            {
                Assert.DoesNotContain(4UL, live);
                Assert.DoesNotContain(5UL, live);
                live.Remove(2);
                return Task.CompletedTask;
            },
            () =>
            {
                if (fail)
                    throw new IOException();

                live.Remove(3);
                return Task.CompletedTask;
            },
            () =>
            {
                Assert.Empty(live);
                commits++;
                return Task.CompletedTask;
            });

        await Assert.ThrowsAsync<IOException>(() => Run(true));
        Assert.Equal(0, commits);
        Assert.Equal(3UL, Assert.Single(live));
        await Run(false);
        Assert.Equal(1, commits);
    }

    /// <summary>Rejects a plan restored against a different role, even with the same category ID.</summary>
    [Fact]
    public void CleanupRequiresOriginalRole()
    {
        var row = new Category
        {
            GuildId = 1,
            CategoryId = 2,
            RoleId = 999,
            BotOwned = true,
            PendingAction = JsonSerializer.Serialize(new CategoryCleanup(1, 2, 3, 9, [4])),
        };

        Assert.Throws<InvalidDataException>(() => CategoryCleanup.Read(row));
    }

    /// <summary>Checks that a private source or either configured exclusion blocks log delivery.</summary>
    [Fact]
    public void RestrictedChannelContentIsExcludedFromLogging()
    {
        Assert.False(GuildPolicy.AllowsLog(false, false, false));
        Assert.False(GuildPolicy.AllowsLog(true, true, false));
        Assert.False(GuildPolicy.AllowsLog(true, false, true));
        Assert.True(GuildPolicy.AllowsLog(true, false, false));
    }

    /// <summary>Verifies cooldown boundaries and independence between guilds and members.</summary>
    [Fact]
    public void RepeatedGeneratorJoinsRespectCooldown()
    {
        var limiter = new RentalCooldown();
        var interval = TimeSpan.FromSeconds(30);
        Assert.True(limiter.TryBegin(1, 22, 1000, interval));
        Assert.False(limiter.TryBegin(1, 22, 30999, interval));
        Assert.True(limiter.TryBegin(2, 22, 1001, interval));
        Assert.True(limiter.TryBegin(1, 33, 1001, interval));
        Assert.True(limiter.TryBegin(1, 22, 31000, interval));
    }

    /// <summary>Checks that management rights require a positive guild setting.</summary>
    [Fact]
    public void RenterManagementIsOptIn()
    {
        var basic = GuildPolicy.RenterPermissions(false);
        var managed = GuildPolicy.RenterPermissions(true);
        Assert.Equal(PermValue.Inherit, basic.ManageChannel);
        Assert.Equal(PermValue.Inherit, basic.MoveMembers);
        Assert.Equal(PermValue.Allow, basic.Connect);
        Assert.Equal(PermValue.Allow, managed.ManageChannel);
        Assert.Equal(PermValue.Allow, managed.MoveMembers);
    }

    /// <summary>Prevents a bot-owned or pending registration from becoming an archive destination.</summary>
    [Fact]
    public void ArchiveDestinationCannotBeRemovedAsGameCategory()
    {
        Assert.True(CategoryCleanup.AllowsDestination(null));
        Assert.True(CategoryCleanup.AllowsDestination(new Category()));
        Assert.False(CategoryCleanup.AllowsDestination(new Category { BotOwned = true }));
        Assert.False(CategoryCleanup.AllowsDestination(new Category { PendingAction = "busy" }));
        Assert.False(CategoryCleanup.CanRemoveSource(42, 42));
        Assert.True(CategoryCleanup.CanRemoveSource(42, 99));
    }

    /// <summary>Verifies the grace period boundary and rejects future or empty dates.</summary>
    [Fact]
    public void RetentionRequiresElapsedGracePeriod()
    {
        var grace = TimeSpan.FromDays(30);
        Assert.False(GuildRetentionService.Expired(0, grace.Ticks, grace));
        Assert.False(GuildRetentionService.Expired(11, 10, grace));
        Assert.False(GuildRetentionService.Expired(1, grace.Ticks, grace));
        Assert.True(GuildRetentionService.Expired(1, grace.Ticks + 1, grace));
    }

    /// <summary>Validates composite key order and rejects incomplete or conflicting indexes.</summary>
    [Fact]
    public void RequiredIndexesAreVerifiedBeforeStartup()
    {
        string[] keys = ValidIndexes();
        DatabaseService.VerifyIndexes(keys);
        foreach (string key in keys)
            Assert.Throws<InvalidOperationException>(() => DatabaseService.VerifyIndexes(keys.Where(x => x != key)));

        Assert.Throws<InvalidOperationException>(() => DatabaseService.VerifyIndexes(keys.Append("SteamLink/U/UserId")));
    }

    /// <summary>Checks that a null REST response removes only a channel that is still missing.</summary>
    /// <returns>A task verifying the guarded cleanup and a cached channel reappearing during lookup.</returns>
    [Fact]
    public async Task MissingRestChannelRemovesRentalRegistration()
    {
        int removed = 0;
        Task Check(bool missing) => RentGeneratorService.ReconcileMissingAsync(
            () => Task.FromResult<IChannel?>(null),
            () => missing,
            () =>
            {
                removed++;
                return Task.CompletedTask;
            },
            CancellationToken.None);

        await Check(false);
        Assert.Equal(0, removed);
        await Check(true);
        Assert.Equal(1, removed);
    }

    /// <summary>Confirms that a failed lookup cannot be mistaken for a missing channel.</summary>
    /// <returns>A task verifying that the failure propagates without calling the deletion callback.</returns>
    [Fact]
    public async Task VoiceLookupFailurePreservesRegistration()
    {
        await Assert.ThrowsAsync<TimeoutException>(() => RentGeneratorService.ReconcileMissingAsync(
            () => Task.FromException<IChannel?>(new TimeoutException()),
            () => true,
            () => throw new InvalidOperationException("Unexpected deletion."),
            CancellationToken.None));
    }

    /// <summary>Verifies that an expired marker and the live membership guard reach the purge transaction.</summary>
    /// <returns>A task that checks the original marker, deletion flag and final guard.</returns>
    [Fact]
    public async Task MissingRestGuildCompletesExpiredRetention()
    {
        var marker = new GuildDeparture { GuildId = 13, RecordedTicks = 1 };
        bool absent = true;
        bool purged = false;
        await GuildRetentionService.ReconcileExpiredAsync(
            marker,
            () => Task.FromResult<IGuild?>(null),
            () => absent,
            (observed, purge, guard) =>
            {
                Assert.Same(marker, observed);
                Assert.True(guard());
                absent = false;
                Assert.False(guard());
                purged = purge;
                return Task.CompletedTask;
            },
            CancellationToken.None);

        Assert.True(purged);
    }

    /// <summary>Simulates the bot rejoining while the REST request is outstanding.</summary>
    /// <returns>A task verifying that the stale response cannot purge the guild.</returns>
    [Fact]
    public async Task GuildReturningDuringLookupPreventsPurge()
    {
        bool absent = true;
        await GuildRetentionService.ReconcileExpiredAsync(
            new GuildDeparture { GuildId = 15, RecordedTicks = 1 },
            () =>
            {
                absent = false;
                return Task.FromResult<IGuild?>(null);
            },
            () => absent,
            (_, _, _) => throw new InvalidOperationException("Unexpected purge."),
            CancellationToken.None);
    }

    /// <summary>Verifies that an inconclusive guild lookup preserves the original marker and data.</summary>
    /// <returns>A task verifying that a transient REST error reaches the worker without a transaction.</returns>
    [Fact]
    public async Task UnavailableRestGuildDefersRetention()
    {
        await Assert.ThrowsAsync<TimeoutException>(() => GuildRetentionService.ReconcileExpiredAsync(
            new GuildDeparture { GuildId = 17, RecordedTicks = 1 },
            () => Task.FromException<IGuild?>(new TimeoutException()),
            () => true,
            (_, _, _) => throw new InvalidOperationException("Unexpected purge."),
            CancellationToken.None));
    }

    /// <summary>Ensures removing a self-service role cannot undo a channel restriction.</summary>
    [Fact]
    public void DeniedPermissionsRejectSelfAssignment()
    {
        var denied = new OverwritePermissions(viewChannel: PermValue.Deny);
        var mixed = new OverwritePermissions(viewChannel: PermValue.Allow, sendMessages: PermValue.Deny);
        var allowed = new OverwritePermissions(viewChannel: PermValue.Allow);
        Assert.False(GameRolePolicy.SafeOverwrite(denied, false));
        Assert.False(GameRolePolicy.SafeOverwrite(denied, true));
        Assert.False(GameRolePolicy.SafeOverwrite(mixed, true));
        Assert.False(GameRolePolicy.SafeOverwrite(allowed, false));
        Assert.True(GameRolePolicy.SafeOverwrite(allowed, true));
        Assert.True(GameRolePolicy.SafeOverwrite(null, false));
    }

    /// <summary>Checks that an already moved channel cannot bypass the archive privacy checks.</summary>
    /// <returns>A task verifying that unsafe recovery stops before parent, role and registration cleanup.</returns>
    [Fact]
    public async Task ResumedArchiveRequiresPrivateChildren()
    {
        var plan = new CategoryCleanup(1, 2, 3, 4, [5]);
        const ulong bot = 7;
        var rules = plan.ArchivePermissions(bot);
        plan.RequireArchivedChild(4, rules.AsEnumerable().Reverse().ToArray(), bot);
        Assert.Throws<InvalidOperationException>(() => plan.RequireArchivedChild(8, rules, bot));
        Assert.Throws<InvalidOperationException>(() => plan.RequireArchivedChild(4, [rules[0]], bot));
        Assert.Throws<InvalidOperationException>(() => plan.RequireArchivedChild(4, [rules[1]], bot));
        Assert.Throws<InvalidOperationException>(() => plan.RequireArchivedChild(4, rules, 8));
        rules.Add(new Overwrite(6, PermissionTarget.Role, new OverwritePermissions(viewChannel: PermValue.Allow)));
        int completed = 0;
        Task Complete()
        {
            completed++;
            return Task.CompletedTask;
        }

        await Assert.ThrowsAsync<InvalidOperationException>(() => plan.RunAsync(
            _ =>
            {
                plan.RequireArchivedChild(4, rules, bot);
                return Task.CompletedTask;
            },
            Complete,
            Complete,
            Complete));
        Assert.Equal(0, completed);
    }

    /// <summary>Rejects additional keys that collapse unrelated messages into a single insert.</summary>
    /// <param name="columns">The columns of an incompatible unique index.</param>
    [Theory]
    [InlineData("ChannelId,GuildId")]
    [InlineData("GuildId,ChannelId")]
    [InlineData("ChannelId")]
    [InlineData("GuildId")]
    [InlineData("channelid,guildid")]
    [InlineData("#")]
    public void ReversedUniqueQuoteIndexIsRejected(string columns)
    {
        Assert.Throws<InvalidOperationException>(() =>
            DatabaseService.VerifyIndexes(ValidIndexes().Append($"QuoteMessage/U/{columns}")));
        DatabaseService.VerifyIndexes(ValidIndexes().Append("QuoteMessage/U/ChannelId,MessageId"));
    }

    /// <summary>Verifies the severity mapping for every Discord.Net logging level.</summary>
    /// <param name="severity">The severity from Discord.Net.</param>
    /// <param name="expected">The corresponding host logger level.</param>
    [Theory]
    [InlineData(LogSeverity.Critical, LogLevel.Critical)]
    [InlineData(LogSeverity.Error, LogLevel.Error)]
    [InlineData(LogSeverity.Warning, LogLevel.Warning)]
    [InlineData(LogSeverity.Info, LogLevel.Information)]
    [InlineData(LogSeverity.Verbose, LogLevel.Debug)]
    [InlineData(LogSeverity.Debug, LogLevel.Trace)]
    public void DiscordLogSeverityMapsCorrectly(LogSeverity severity, LogLevel expected) =>
        Assert.Equal(expected, DiscordLoggingService.ToLogLevel(severity));

    /// <summary>Ensures provider output contains useful diagnostic frames without nested secrets.</summary>
    [Fact]
    public void SensitiveFailuresKeepFramesWithoutCredentials()
    {
        const string sensitive = "https://test.invalid/?key=example-secret";
        Assert.Equal("[redacted]", DiscordLoggingService.SafeText(sensitive));
        Assert.Equal("[redacted]", DiscordLoggingService.SafeText("Authorization: Bot example"));
        Assert.Equal("[redacted]", DiscordLoggingService.SafeText("Sent abc123", "abc123"));
        Assert.Equal("Connected", DiscordLoggingService.SafeText("Connected"));
        try
        {
            throw new InvalidOperationException(sensitive, new IOException("example-secret"));
        }
        catch (InvalidOperationException error)
        {
            var sanitized = LogDiagnostics.Sanitize(error);
            Assert.NotNull(sanitized.InnerException);
            Assert.Contains(nameof(IOException), sanitized.InnerException.Message);
            Assert.Contains(nameof(SensitiveFailuresKeepFramesWithoutCredentials), sanitized.StackTrace);
            Assert.DoesNotContain("example-secret", sanitized.ToString());
        }
    }

    /// <summary>Builds a valid set of index signatures for negative schema tests.</summary>
    /// <returns>The required unique and lookup indexes.</returns>
    private static string[] ValidIndexes() =>
        [
            "GuildConfig/U/GuildId",
            "Category/U/CategoryId",
            "Category/U/RoleId",
            "Category/U/Name,GuildId",
            "SteamLink/U/GuildId,UserId",
            "QuoteMessage/U/MessageId",
            "QuoteMessage/I/GuildId,ChannelId",
            "GuildDeparture/U/GuildId",
        ];
}
