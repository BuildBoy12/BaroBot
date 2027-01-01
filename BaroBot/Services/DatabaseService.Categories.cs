// -----------------------------------------------------------------------
// <copyright file="DatabaseService.Categories.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Services;

using BaroBot.Database.Domain;

public sealed partial class DatabaseService
{
    /// <summary>Updates only the address fields on a live registration.</summary>
    /// <param name="category">The original guild and registration identities.</param>
    /// <param name="address">The verified IP address or host name.</param>
    /// <param name="resolve">Whether to resolve the address on each lookup.</param>
    /// <returns>The task returning the updated registration, or null if it became unavailable.</returns>
    internal Task<Category?> SetAddressAsync(Category category, string address, bool resolve) =>
        EditCategoryAsync(category, current =>
        {
            current.Ip = address;
            current.ResolveIpOnQuery = resolve;
        });

    /// <summary>Updates only the Steam app ID of a live registration.</summary>
    /// <param name="category">The original guild and registration identities.</param>
    /// <param name="gameId">The Steam app ID, or zero to detach the game.</param>
    /// <returns>The task returning the updated registration, or null if unavailable.</returns>
    internal Task<Category?> SetGameAsync(Category category, int gameId) =>
        EditCategoryAsync(category, current => current.GameId = gameId);

    /// <summary>Records a validated plan before any Discord objects are changed.</summary>
    /// <param name="category">The registration validated by the caller.</param>
    /// <param name="plan">The serialized, immutable resource list and destination.</param>
    /// <returns>The task returning the committed registration, or null after a conflicting edit.</returns>
    internal Task<Category?> BeginCleanupAsync(Category category, string plan) =>
        EditCategoryAsync(category, current => current.PendingAction = plan, true);

    /// <summary>Loads the current row inside a versioned transaction. Missing rows are never inserted.</summary>
    /// <param name="expected">The registration selected by the command.</param>
    /// <param name="change">The specific fields to change on the managed instance.</param>
    /// <param name="requireRevision">Whether the caller must have seen the current revision.</param>
    /// <returns>The task returning the updated registration or null if a precondition failed.</returns>
    private async Task<Category?> EditCategoryAsync(Category expected, Action<Category> change, bool requireRevision = false)
    {
        Category? updated = null;
        await RunTransactionAsync(async session =>
        {
            updated = null;
            var current = await session.GetAsync<Category>(expected.Id);
            if (current is null || current.GuildId != expected.GuildId || current.CategoryId != expected.CategoryId ||
                current.RoleId != expected.RoleId || current.PendingAction is not null ||
                (requireRevision && current.Revision != expected.Revision))
                return;

            change(current);
            updated = current;
        });

        return updated;
    }
}
