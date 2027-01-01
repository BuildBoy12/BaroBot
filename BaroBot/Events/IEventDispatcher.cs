// -----------------------------------------------------------------------
// <copyright file="IEventDispatcher.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Events;

using BaroBot.Events.Events;

/// <summary>
/// An interface to define what events exist.
/// </summary>
public interface IEventDispatcher
{
    /// <summary>
    /// The event that fires when a category is created.
    /// </summary>
    event Func<CategoryCreatedEvent, Task>? CategoryCreated;

    /// <summary>
    /// Notifies subscribers that a category registration has been saved.
    /// </summary>
    /// <param name="evt">The event describing the registered category.</param>
    /// <returns>A task that completes when notification finishes.</returns>
    Task RaiseCategoryCreatedAsync(CategoryCreatedEvent evt);
}
