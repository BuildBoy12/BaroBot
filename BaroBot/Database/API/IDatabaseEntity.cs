// -----------------------------------------------------------------------
// <copyright file="IDatabaseEntity.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Services.API;

using Discord.WebSocket;

/// <summary>
/// Defines the contract for entities to be stored in the database.
/// </summary>
public interface IDatabaseEntity
{
    /// <summary>
    /// Gets or sets the id of the entity.
    /// </summary>
    Guid Id { get; set; }

    /// <summary>
    /// Defines what to execute when an entity is created.
    /// </summary>
    /// <param name="client">An instance of the <see cref="DiscordSocketClient"/> class.</param>
    public void OnCreate(DiscordSocketClient client)
    {
    }

    /// <summary>
    /// Defines what to execute when an entity is deleted.
    /// </summary>
    /// <param name="client">An instance of the <see cref="DiscordSocketClient"/> class.</param>
    public void OnDelete(DiscordSocketClient client)
    {
    }
}