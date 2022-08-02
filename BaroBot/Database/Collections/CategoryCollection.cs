// -----------------------------------------------------------------------
// <copyright file="CategoryCollection.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Database.Collections;

using BaroBot.Database.API;
using BaroBot.Database.Models;
using Discord;
using Discord.WebSocket;
using LiteDB;

/// <summary>
/// A <see cref="DatabaseCollection{T}"/> of <see cref="Category"/>.
/// </summary>
public class CategoryCollection : DatabaseCollection<Category>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="CategoryCollection"/> class.
    /// </summary>
    /// <param name="database">The instance of <see cref="LiteDatabase"/> containing the Collection.</param>
    public CategoryCollection(LiteDatabase database)
        : base(database)
    {
    }

    /// <summary>
    /// Gets a <see cref="Category"/> filtered by name and <see cref="IGuild"/>.
    /// </summary>
    /// <param name="name">The name of the category.</param>
    /// <param name="guild">The <see cref="IGuild"/> the category is in.</param>
    /// <returns>The found category, or <see langword="null"/> if a match is not found.</returns>
    public Category? Get(string name, IGuild guild) => Collection.FindOne(category => category.GuildId == guild.Id && category.Name == name);

    /// <summary>
    /// Gets a <see cref="Category"/> filtered by <see cref="SocketCategoryChannel"/> and <see cref="IGuild"/>.
    /// </summary>
    /// <param name="socketCategory">The <see cref="SocketCategoryChannel"/> that is registered to a <see cref="Category"/>.</param>
    /// <param name="guild">The <see cref="IGuild"/> the category is in.</param>
    /// <returns>The found category, or <see langword="null"/> if a match is not found.</returns>
    public Category? Get(SocketCategoryChannel socketCategory, IGuild guild) => Collection.FindOne(category => category.GuildId == guild.Id && category.CategoryId == socketCategory.Id);

    /// <summary>
    /// Gets a <see cref="Category"/> filtered by <see cref="IRole"/> and <see cref="IGuild"/>.
    /// </summary>
    /// <param name="role">The <see cref="IRole"/> that is registered to a <see cref="Category"/>.</param>
    /// <param name="guild">The <see cref="IGuild"/> the category is in.</param>
    /// <returns>The found category, or <see langword="null"/> if a match is not found.</returns>
    public Category? Get(IRole role, IGuild guild) => Collection.FindOne(category => category.GuildId == guild.Id && category.RoleId == role.Id);

    /// <summary>
    /// Gets an <see cref="IEnumerable{T}"/> of categories that are within the specified <see cref="IGuild"/>.
    /// </summary>
    /// <param name="guild">The <see cref="IGuild"/> to get the Collection from.</param>
    /// <returns>The found categories.</returns>
    public IEnumerable<Category> Get(IGuild guild) => Collection.Find(category => category.GuildId == guild.Id);
}