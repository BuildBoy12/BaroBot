// -----------------------------------------------------------------------
// <copyright file="CategoryCleanup.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Services;

using System.Text.Json;
using System.Text.Json.Serialization;
using BaroBot.Database.Domain;
using Discord;

/// <summary>Freezes the exact Discord resources approved by a destructive command.</summary>
/// <param name="GuildId">The guild containing the registration.</param>
/// <param name="SourceId">The confirmed category ID.</param>
/// <param name="RoleId">The dedicated role ID.</param>
/// <param name="DestinationId">The archive category, or zero for deletion.</param>
/// <param name="Children">Only the children present at confirmation.</param>
internal sealed record CategoryCleanup(
    [property: JsonRequired] ulong GuildId,
    [property: JsonRequired] ulong SourceId,
    [property: JsonRequired] ulong RoleId,
    [property: JsonRequired] ulong DestinationId,
    [property: JsonRequired] ulong[] Children)
{
    /// <summary>Gets the action the administrator must repeat to resume.</summary>
    internal string Operation => DestinationId == 0 ? "remove" : "archive";

    /// <summary>Determines whether a destination is independent of bot-managed game categories.</summary>
    /// <param name="registration">The current registration for the destination, if any.</param>
    /// <returns>True for an unregistered or imported category with no pending operation.</returns>
    internal static bool AllowsDestination(Category? registration) =>
        registration is null or { BotOwned: false, PendingAction: null };

    /// <summary>Protects the active archive from destructive game category commands.</summary>
    /// <param name="source">The category selected for removal.</param>
    /// <param name="archive">The current guild archive, if configured.</param>
    /// <returns>True when the selected category is independent of the archive.</returns>
    internal static bool CanRemoveSource(ulong source, ulong? archive) => source != archive;

    /// <summary>Reads a plan only if all resource identities still match the original registration.</summary>
    /// <param name="row">The registration containing the serialized plan.</param>
    /// <returns>The validated cleanup request.</returns>
    /// <exception cref="InvalidDataException">A resource identity or the child list is invalid.</exception>
    internal static CategoryCleanup Read(Category row)
    {
        var plan = JsonSerializer.Deserialize<CategoryCleanup>(row.PendingAction ?? "null");
        if (plan is null || !row.BotOwned || plan.GuildId != row.GuildId || plan.SourceId != row.CategoryId ||
            plan.RoleId != row.RoleId || plan.DestinationId == plan.SourceId || plan.Children is null ||
            plan.Children.Length != plan.Children.Distinct().Count() || plan.Children.Any(id => id == 0))
            throw new InvalidDataException("The saved cleanup plan does not match the registration.");

        return plan;
    }

    /// <summary>Builds the complete set of explicit permissions for an archived channel.</summary>
    /// <param name="botId">The guild member ID of this bot.</param>
    /// <returns>A new list denying visibility to everyone and granting it only to the bot.</returns>
    internal List<Overwrite> ArchivePermissions(ulong botId) =>
    [
        new(GuildId, PermissionTarget.Role, new OverwritePermissions(viewChannel: PermValue.Deny)),
        new(botId, PermissionTarget.User, new OverwritePermissions(viewChannel: PermValue.Allow)),
    ];

    /// <summary>Checks a surviving child against the recorded destination and the exact private overwrites.</summary>
    /// <param name="parentId">The current parent reported by Discord.</param>
    /// <param name="rules">The current channel permission overwrites.</param>
    /// <param name="botId">The member ID of this bot.</param>
    /// <exception cref="InvalidOperationException">A child is outside the archive or has unexpected permissions.</exception>
    internal void RequireArchivedChild(ulong? parentId, IReadOnlyCollection<Overwrite> rules, ulong botId)
    {
        var expected = ArchivePermissions(botId);
        if (DestinationId == 0 || parentId != DestinationId || rules.Count != expected.Count ||
            !expected.All(rule => rules.Any(current =>
                current.TargetType == rule.TargetType && current.TargetId == rule.TargetId &&
                current.Permissions.AllowValue == rule.Permissions.AllowValue &&
                current.Permissions.DenyValue == rule.Permissions.DenyValue)))
            throw new InvalidOperationException("An archived child has the wrong parent or permissions.");
    }

    /// <summary>Verifies the archive, all surviving children and the original parent before irreversible cleanup.</summary>
    /// <param name="channels">A fresh REST inventory of the guild channels.</param>
    /// <param name="botId">The guild member ID of the bot.</param>
    /// <param name="parentRemoved">Whether the original category must already be gone.</param>
    /// <exception cref="InvalidOperationException">Discord state is inconsistent with the saved operation.</exception>
    internal void VerifyInventory(IEnumerable<IGuildChannel> channels, ulong botId, bool parentRemoved)
    {
        bool foundDestination = DestinationId == 0;
        foreach (var channel in channels)
        {
            if (channel.GuildId != GuildId || (parentRemoved && channel.Id == SourceId))
                throw new InvalidOperationException("Guild or original category state changed.");

            if (channel.Id == DestinationId && channel is ICategoryChannel)
                foundDestination = true;

            ulong? parent = (channel as INestedChannel)?.CategoryId;
            if (parent == SourceId)
                throw new InvalidOperationException("The source category still contains channels.");

            if (Children.Contains(channel.Id))
                RequireArchivedChild(parent, channel.PermissionOverwrites, botId);
        }

        if (!foundDestination)
            throw new InvalidOperationException("The configured archive no longer exists.");
    }

    /// <summary>Runs idempotent steps in dependency order and retains the plan on any failure.</summary>
    /// <param name="child">Moves or deletes one approved child after verifying its current location.</param>
    /// <param name="parent">Removes the original category if it is empty.</param>
    /// <param name="role">Removes the dedicated role if it is still safe.</param>
    /// <param name="finish">Deletes the registration and its plan in the final transaction.</param>
    /// <returns>A task that completes only after every step succeeds.</returns>
    internal async Task RunAsync(Func<ulong, Task> child, Func<Task> parent, Func<Task> role, Func<Task> finish)
    {
        foreach (ulong id in Children)
            await child(id);

        await parent();
        await role();
        await finish();
    }
}
