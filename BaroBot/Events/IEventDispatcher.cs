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
    /// Fires the <see cref="CategoryCreated"/> event when a category is created.
    /// </summary>
    /// <param name="evt">An instance of the <see cref="CategoryCreatedEvent"/> class.</param>
    /// <returns>>A <see cref="Task"/> representing the asynchronous operation.</returns>
    Task RaiseCategoryCreatedAsync(CategoryCreatedEvent evt);
}