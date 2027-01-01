// -----------------------------------------------------------------------
// <copyright file="SteamLink.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Database.Domain;

using BaroBot.Database.API;

/// <summary>
/// Represents a link between a user's steam and discord accounts.
/// </summary>
public class SteamLink : IDatabaseEntity
{
    /// <summary>
    /// Initializes a new instance of the <see cref="SteamLink"/> class.
    /// </summary>
    public SteamLink()
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="SteamLink"/> class.
    /// </summary>
    /// <param name="userId">The Discord user ID of the linked member.</param>
    /// <param name="steamId">The SteamID64 of the associated profile.</param>
    /// <param name="knownGames">The Steam app IDs from the last successful lookup.</param>
    /// <param name="updateAutomatically">Whether automatic role grants are enabled for this link.</param>
    public SteamLink(ulong userId, string steamId, List<int> knownGames, bool updateAutomatically)
    {
        UserId = userId;
        SteamId = steamId;
        KnownGames = knownGames;
        UpdateAutomatically = updateAutomatically;
    }

    /// <inheritdoc />
    public virtual Guid Id { get; set; }

    /// <summary>Gets or sets the consenting server. Zero is an inactive legacy link.</summary>
    public virtual ulong GuildId { get; set; }

    /// <summary>
    /// Gets or sets the discord account id.
    /// </summary>
    public virtual ulong UserId { get; set; }

    /// <summary>
    /// Gets or sets the steam account id.
    /// </summary>
    public virtual string SteamId { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the games the user is known to have.
    /// </summary>
    public virtual List<int>? KnownGames { get; set; } = new();

    /// <summary>
    /// Gets or sets the last time the games were queried, in UTC ticks.
    /// </summary>
    public virtual long LastQueried { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether roles will be added automatically when a new category is created.
    /// </summary>
    public virtual bool UpdateAutomatically { get; set; }
}
