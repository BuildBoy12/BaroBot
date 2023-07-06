// -----------------------------------------------------------------------
// <copyright file="IDatabaseEntity.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Database.API;

/// <summary>
/// Defines the contract for entities to be stored in the database.
/// </summary>
public interface IDatabaseEntity
{
    /// <summary>
    /// Gets or sets the id of the entity.
    /// </summary>
    Guid Id { get; set; }
}