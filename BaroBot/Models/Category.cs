// -----------------------------------------------------------------------
// <copyright file="Category.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Models;

using Discord;
using Discord.Rest;
using Discord.WebSocket;

/// <summary>
/// Represents a generated category.
/// </summary>
[Serializable]
public class Category : IComparable<Category>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="Category"/> class.
    /// </summary>
    public Category()
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="Category"/> class.
    /// </summary>
    /// <param name="category">The created category.</param>
    /// <param name="role">The role correlated with the category.</param>
    public Category(RestCategoryChannel category, RestRole role)
    {
        Name = category.Name;
        GuildId = category.GuildId;
        CategoryId = category.Id;
        RoleId = role.Id;
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="Category"/> class.
    /// </summary>
    /// <param name="category">The created category.</param>
    /// <param name="role">The role correlated with the category.</param>
    public Category(SocketCategoryChannel category, IRole role)
    {
        Name = category.Name;
        GuildId = category.Guild.Id;
        CategoryId = category.Id;
        RoleId = role.Id;
    }

    /// <summary>
    /// Gets or sets the id of the category.
    /// </summary>
    public int Id { get; set; }

    /// <summary>
    /// Gets or sets name of the category.
    /// </summary>
    public string? Name { get; set; }

    /// <summary>
    /// Gets or sets the id of the guild the category was created in.
    /// </summary>
    public ulong GuildId { get; set; }

    /// <summary>
    /// Gets or sets the id of the category.
    /// </summary>
    public ulong CategoryId { get; set; }

    /// <summary>
    /// Gets or sets the id of the role.
    /// </summary>
    public ulong RoleId { get; set; }

    /// <inheritdoc />
    public int CompareTo(Category? other)
    {
        if (ReferenceEquals(this, other))
            return 0;
        if (ReferenceEquals(null, other))
            return 1;
        return Id.CompareTo(other.Id);
    }
}