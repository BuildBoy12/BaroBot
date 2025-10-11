// -----------------------------------------------------------------------
// <copyright file="CategoryCreatedEvent.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Events.Events;

using BaroBot.Database.Domain;

/// <summary>
/// Fires when a category is created.
/// </summary>
public class CategoryCreatedEvent
{
    /// <summary>
    /// Initializes a new instance of the <see cref="CategoryCreatedEvent"/> class.
    /// </summary>
    /// <param name="category">The new category.</param>
    public CategoryCreatedEvent(Category category)
    {
        Category = category;
    }

    /// <summary>
    /// Gets the new category.
    /// </summary>
    public Category Category { get; }
}