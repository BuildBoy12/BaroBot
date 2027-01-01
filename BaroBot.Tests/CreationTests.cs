// -----------------------------------------------------------------------
// <copyright file="CreationTests.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Tests;

using BaroBot.Commands.CategoryCommands;
using BaroBot.Database.Domain;
using BaroBot.Services;
using Xunit;

/// <summary>
/// Tests rollback, concurrent creation and eligibility for automatic game roles.
/// </summary>
public sealed class CreationTests
{
    /// <summary>
    /// Verifies that a failed save undoes tracked objects in reverse creation order.
    /// </summary>
    /// <returns>A task that completes once the rollback order has been verified.</returns>
    [Fact]
    public async Task PartialFailureUndoesOnlyCreatedObjectsInReverseOrder()
    {
        List<int> calls = new();
        await Assert.ThrowsAsync<IOException>(async () =>
        {
            await using var creation = new DiscordCreation(1);
            foreach (int id in new[] { 10, 20, 30 })
            {
                creation.Track((ulong)id, () =>
                {
                    calls.Add(id);
                    return Task.FromResult(true);
                });
            }

            await creation.SaveAsync(() => Task.FromException(new IOException()), () => Task.FromResult(false));
        });

        Assert.Equal(new[] { 30, 20, 10 }, calls);
    }

    /// <summary>
    /// Verifies that a failed verification query leaves the Discord resources intact.
    /// </summary>
    /// <returns>A task that completes after checking the propagated error and cleanup decision.</returns>
    [Fact]
    public async Task UnknownCommitOutcomePreservesDiscordObjects()
    {
        bool deleted = false;
        await Assert.ThrowsAsync<TimeoutException>(async () =>
        {
            await using var creation = new DiscordCreation(1);
            creation.Track(10, () => Task.FromResult(deleted = true));
            await creation.SaveAsync(
                () => Task.FromException(new IOException()),
                () => Task.FromException<bool>(new TimeoutException()));
        });

        Assert.False(deleted);
    }

    /// <summary>
    /// Verifies that a confirmed save survives an error when notifying the caller.
    /// </summary>
    /// <returns>A task that completes after checking that cleanup was skipped.</returns>
    [Fact]
    public async Task ConfirmedSaveSurvivesNotificationFailure()
    {
        bool deleted = false;
        await Assert.ThrowsAsync<InvalidOperationException>(async () =>
        {
            await using var creation = new DiscordCreation(1);
            creation.Track(10, () => Task.FromResult(deleted = true));
            await creation.SaveAsync(() => Task.FromException(new IOException()), () => Task.FromResult(true));
            throw new InvalidOperationException("Notification unavailable");
        });

        Assert.False(deleted);
    }

    /// <summary>
    /// Verifies that an unsafe child removal stops cleanup of dependent resources.
    /// </summary>
    /// <returns>A task that completes after the cleanup scope has been disposed.</returns>
    [Fact]
    public async Task OccupiedChildProtectsItsParentAndRole()
    {
        bool removedParent = false;
        await using (var creation = new DiscordCreation(1))
        {
            creation.Track(10, () => Task.FromResult(removedParent = true));
            creation.Track(20, () => Task.FromResult(false));
        }

        Assert.False(removedParent);
    }

    /// <summary>
    /// Verifies that concurrent requests can create the same registration only once.
    /// </summary>
    /// <returns>A task that completes after all ten requests and the creation count check.</returns>
    [Fact]
    public async Task ConcurrentCreatesRecheckNameInsideGuildLock()
    {
        bool exists = false;
        int created = 0;
        async Task Create()
        {
            using var lease = await DiscordCreation.EnterGuildAsync(123);
            if (exists)
                return;

            await Task.Yield();
            exists = true;
            created++;
        }

        await Task.WhenAll(Enumerable.Range(0, 10).Select(_ => Create()));
        Assert.Equal(1, created);
    }

    /// <summary>
    /// Checks the criteria for scheduling automatic Steam grants.
    /// </summary>
    /// <param name="approved">Whether the category allows self-assignment.</param>
    /// <param name="gameId">The configured Steam app ID.</param>
    /// <param name="expected">Whether the category should be queued.</param>
    [Theory]
    [InlineData(true, 12, true)]
    [InlineData(false, 12, false)]
    [InlineData(true, 0, false)]
    [InlineData(true, -1, false)]
    public void GrantsRequireApprovedGameRole(bool approved, int gameId, bool expected)
    {
        var category = new Category { SelfAssignable = approved, GameId = gameId, BotOwned = false };
        Assert.Equal(expected, CategoryCommand.ShouldQueueGrants(category));
    }
}
