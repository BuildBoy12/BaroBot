// -----------------------------------------------------------------------
// <copyright file="CategorizedCommandModule.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.API;

using Discord.Interactions;

/// <summary>
/// Allows for categorization of interaction modules.
/// </summary>
public abstract class CategorizedCommandModule : InteractionModuleBase<SocketInteractionContext>
{
    /// <summary>
    /// Gets or sets the name of the category.
    /// </summary>
    public abstract string Category { get; set; }
}