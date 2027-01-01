// -----------------------------------------------------------------------
// <copyright file="EventDispatcher.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Events;

using BaroBot.Events.Events;

/// <summary>
/// Handles the firing of events.
/// </summary>
public class EventDispatcher : IEventDispatcher
{
    /// <inheritdoc />
    public event Func<CategoryCreatedEvent, Task>? CategoryCreated;

    /// <summary>
    /// Invokes category registration subscribers sequentially in subscription order.
    /// </summary>
    /// <param name="evt">The event describing the newly saved category.</param>
    /// <returns>A task that completes when the subscribers have finished or immediately if none are registered.</returns>
    public async Task RaiseCategoryCreatedAsync(CategoryCreatedEvent evt)
    {
        if (CategoryCreated is null)
            return;

        var handlers = CategoryCreated.GetInvocationList().Cast<Func<CategoryCreatedEvent, Task>>();
        foreach (var handler in handlers)
            await handler(evt);
    }
}
