// -----------------------------------------------------------------------
// <copyright file="SteamLink.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

using BaroBot.Services.API;

namespace BaroBot.Services.Domain;

using Services.API;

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
    /// <param name="userId"><see cref="UserId"/>.</param>
    /// <param name="steamId"><see cref="SteamId"/>.</param>
    /// <param name="knownGames"><see cref="KnownGames"/>.</param>
    /// <param name="updateAutomatically"><see cref="UpdateAutomatically"/>.</param>
    public SteamLink(ulong userId, string steamId, List<int> knownGames, bool updateAutomatically)
    {
        UserId = userId;
        SteamId = steamId;
        KnownGames = knownGames;
        UpdateAutomatically = updateAutomatically;
    }

    /// <inheritdoc />
    public Guid Id { get; set; }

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
    public virtual List<int> KnownGames { get; set; } = new();

    /// <summary>
    /// Gets or sets a value indicating whether roles will be added automatically when a new category is created.
    /// </summary>
    public virtual bool UpdateAutomatically { get; set; }

    /// <summary>
    /// Updates properties when an account is resynced.
    /// </summary>
    /// <param name="steamId"><see cref="SteamId"/>.</param>
    /// <param name="knownGames"><see cref="KnownGames"/>.</param>
    /// <param name="updateAutomatically"><see cref="UpdateAutomatically"/>.</param>
    public void Update(string steamId, List<int> knownGames, bool updateAutomatically)
    {
        SteamId = steamId;
        KnownGames = knownGames;
        UpdateAutomatically = updateAutomatically;
    }
}