// -----------------------------------------------------------------------
// <copyright file="DiscordCreation.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Services;

using Discord;
using Discord.Rest;
using Discord.WebSocket;
using Microsoft.Extensions.Logging;

/// <summary>
/// Tracks newly created Discord resources until the database confirms their registration.
/// </summary>
/// <param name="guildId">The ID of the guild in which resources are created.</param>
/// <param name="logger">The host logger for structured operational events.</param>
internal sealed class DiscordCreation(ulong guildId, ILogger? logger = null) : IAsyncDisposable
{
    // Include imports in the same critical section. The database unique index covers separate bot processes.
    private static readonly SemaphoreSlim[] Gates = Enumerable.Range(0, 128).Select(_ => new SemaphoreSlim(1, 1)).ToArray();
    private readonly Stack<(ulong Id, Func<Task<bool>> Undo)> _created = new();
    private bool _complete;

    /// <summary>
    /// Attempts to undo uncommitted creations in reverse order, stopping at the first unsafe or failed removal.
    /// </summary>
    /// <returns>A value task that completes after cleanup or after logging the remaining resource IDs.</returns>
    public async ValueTask DisposeAsync()
    {
        if (_complete)
            return;

        _complete = true;
        while (_created.TryPeek(out var step))
        {
            try
            {
                if (!await step.Undo())
                {
                    Report("resource occupied, changed or unavailable");
                    return;
                }

                _created.Pop();
            }
            catch (Exception error)
            {
                Report(error.GetType().Name);
                return;
            }
        }
    }

    /// <summary>
    /// Serializes category creation and import operations for the same guild.
    /// </summary>
    /// <param name="guildId">The ID of the guild whose registration is changing.</param>
    /// <returns>A task that returns a lease. Disposing the lease releases the shared gate.</returns>
    internal static async Task<IDisposable> EnterGuildAsync(ulong guildId)
    {
        var gate = Gates[(int)((guildId ^ (guildId >> 22)) % (ulong)Gates.Length)];
        await gate.WaitAsync();
        return new Lease(gate);
    }

    /// <summary>
    /// Checks a newly created channel for changes, occupants and messages before deleting it.
    /// </summary>
    /// <param name="guild">The guild containing the channel.</param>
    /// <param name="created">The channel returned by the creation request.</param>
    /// <param name="parent">The expected category ID, or <see langword="null"/> for a channel outside a category.</param>
    /// <returns>
    /// A task that returns <see langword="true"/> after deletion or <see langword="false"/> if the checks cannot
    /// establish that removal is safe.
    /// </returns>
    internal static async Task<bool> UndoChannelAsync(SocketGuild guild, RestTextChannel created, ulong? parent)
    {
        if (!((IGuild)guild).Available || !guild.IsSynced ||
            guild.GetChannel(created.Id) is not SocketTextChannel live ||
            live.CategoryId != parent || live.Name != created.Name || live is SocketVoiceChannel { ConnectedUsers.Count: > 0 })
            return false;

        var permissions = guild.CurrentUser.GetPermissions(live);
        if (!permissions.ViewChannel || !permissions.ReadMessageHistory ||
            (await created.GetMessagesAsync(1).FlattenAsync()).Any())
            return false;

        if (!((IGuild)guild).Available || guild.GetChannel(created.Id) is not SocketTextChannel current ||
            current.CategoryId != parent || current.Name != created.Name || current is SocketVoiceChannel { ConnectedUsers.Count: > 0 })
            return false;

        await created.DeleteAsync();
        return true;
    }

    /// <summary>
    /// Waits briefly for channel deletions to reach the socket cache before removing an empty category.
    /// </summary>
    /// <param name="guild">The guild containing the category.</param>
    /// <param name="parent">The category created by the failed operation.</param>
    /// <returns>
    /// A task that returns <see langword="true"/> if the unchanged, empty category was deleted or
    /// <see langword="false"/> if it was retained.
    /// </returns>
    internal static async Task<bool> UndoParentAsync(SocketGuild guild, RestCategoryChannel parent)
    {
        // Let socket events for the deleted children arrive. Never delete a parent with unknown children.
        for (int attempt = 0; attempt < 10; attempt++)
        {
            if (!((IGuild)guild).Available || !guild.IsSynced)
                return false;

            if (guild.GetCategoryChannel(parent.Id) is { } current && current.Name == parent.Name && !current.Channels.Any())
            {
                await parent.DeleteAsync();
                return true;
            }

            await Task.Delay(100);
        }

        return false;
    }

    /// <summary>
    /// Removes a newly created role only when membership is known and the role remains unused and unprivileged.
    /// </summary>
    /// <param name="guild">The guild containing the role.</param>
    /// <param name="created">The role returned by the creation request.</param>
    /// <returns>
    /// A task that returns <see langword="true"/> if the role was deleted or <see langword="false"/> if any safety
    /// check failed.
    /// </returns>
    internal static async Task<bool> UndoRoleAsync(SocketGuild guild, RestRole created)
    {
        if (!((IGuild)guild).Available || !guild.HasAllMembers || guild.GetRole(created.Id) is not { } live ||
            live.Name != created.Name || live.IsManaged || live.Permissions.RawValue != 0 || live.Members.Any() ||
            guild.Channels.Any(channel => channel.GetPermissionOverwrite(live).HasValue))
            return false;

        await created.DeleteAsync();
        return true;
    }

    /// <summary>
    /// Registers a resource for cleanup if creation fails.
    /// </summary>
    /// <param name="id">The Discord resource ID to report if cleanup stops.</param>
    /// <param name="undo">A callback that returns <see langword="true"/> after safely removing the resource.</param>
    internal void Track(ulong id, Func<Task<bool>> undo) => _created.Push((id, undo));

    /// <summary>
    /// Saves the registration and verifies its existence if the database does not acknowledge the write.
    /// </summary>
    /// <param name="insert">The operation that inserts the registration.</param>
    /// <param name="exists">A query that checks for this specific registration after an insert error.</param>
    /// <returns>
    /// A task that completes when the insert succeeds or the registration is confirmed. An inconclusive check
    /// preserves the Discord resources and propagates the error.
    /// </returns>
    internal async Task SaveAsync(Func<Task> insert, Func<Task<bool>> exists)
    {
        try
        {
            await insert();
        }
        catch
        {
            // The server may have committed just before we lost the acknowledgement.
            bool saved;
            try
            {
                saved = await exists();
            }
            catch
            {
                _complete = true;
                Report("database outcome unknown");
                throw;
            }

            if (!saved)
                throw;
        }

        // Neither a notification failure nor an expired Discord response can undo a committed creation.
        _complete = true;
    }

    /// <summary>
    /// Logs the guild and resource IDs that still require review.
    /// </summary>
    /// <param name="reason">The reason automatic cleanup stopped.</param>
    private void Report(string reason) =>
        logger?.LogError(
            "Review incomplete Discord creation in guild {GuildId} ({Reason}). Remaining IDs: {ResourceIds}.",
            guildId,
            reason,
            string.Join(", ", _created.Select(x => x.Id)));

    /// <summary>
    /// Releases a guild creation gate once when disposed.
    /// </summary>
    /// <param name="gate">The gate acquired by the caller.</param>
    private sealed class Lease(SemaphoreSlim gate) : IDisposable
    {
        private int _released;

        /// <summary>
        /// Releases the gate on the first disposal.
        /// </summary>
        public void Dispose()
        {
            if (Interlocked.Exchange(ref _released, 1) == 0)
                gate.Release();
        }
    }
}
