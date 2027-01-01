// -----------------------------------------------------------------------
// <copyright file="CommandCatalog.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Services;

using Discord;

/// <summary>Shares the registration result across transient interaction modules.</summary>
public sealed class CommandCatalog
{
    private Snapshot? _current;

    /// <summary>
    /// Replaces the command catalog with a sorted snapshot of a successful registration.
    /// </summary>
    /// <param name="guildId">The test guild ID, or <see langword="null"/> for global commands.</param>
    /// <param name="commands">The commands returned by Discord for this registration.</param>
    internal void Publish(ulong? guildId, IEnumerable<IApplicationCommand> commands)
    {
        var sorted = commands.OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase).ToArray();
        Volatile.Write(ref _current, new Snapshot(guildId, sorted));
    }

    /// <summary>
    /// Looks up the registered commands available in the requested context.
    /// </summary>
    /// <param name="guildId">The invoking guild ID, or <see langword="null"/> for a direct message.</param>
    /// <returns>
    /// The sorted commands, or <see langword="null"/> if registration is pending or restricted to another guild.
    /// </returns>
    internal IReadOnlyList<IApplicationCommand>? For(ulong? guildId)
    {
        var current = Volatile.Read(ref _current);
        return current is not null && (current.GuildId is null || current.GuildId == guildId)
            ? current.Commands
            : null;
    }

    /// <summary>
    /// Keeps a command list and its registration scope together.
    /// </summary>
    /// <param name="GuildId">The test guild ID, or <see langword="null"/> for global registration.</param>
    /// <param name="Commands">The commands sorted by name.</param>
    private sealed record Snapshot(ulong? GuildId, IApplicationCommand[] Commands);
}
