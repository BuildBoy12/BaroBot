// -----------------------------------------------------------------------
// <copyright file="Category.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Database.Domain;

using System.Net;
using System.Net.Sockets;
using BaroBot.Database.API;
using Discord;
using Discord.Rest;
using Discord.WebSocket;

/// <summary>
/// Represents a generated category.
/// </summary>
public class Category : IDatabaseEntity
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
    /// <param name="gameId">The id of the steam game.</param>
    public Category(RestCategoryChannel category, RestRole role, int gameId)
    {
        BotOwned = true;
        SelfAssignable = true;
        Name = category.Name;
        GuildId = category.GuildId;
        CategoryId = category.Id;
        RoleId = role.Id;
        GameId = gameId;
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="Category"/> class.
    /// </summary>
    /// <param name="category">The created category.</param>
    /// <param name="role">The role correlated with the category.</param>
    /// <param name="gameId">The id of the steam game.</param>
    public Category(SocketCategoryChannel category, IRole role, int gameId)
    {
        Name = category.Name;
        GuildId = category.Guild.Id;
        CategoryId = category.Id;
        RoleId = role.Id;
        GameId = gameId;
    }

    /// <summary>Gets or sets the optimistic concurrency version assigned by NHibernate.</summary>
    public virtual int Revision { get; set; }

    /// <summary>Gets or sets the confirmed cleanup plan, or null while the category is active.</summary>
    public virtual string? PendingAction { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the bot created this category and role.
    /// </summary>
    public virtual bool BotOwned { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether this is an explicitly approved game role.
    /// </summary>
    public virtual bool SelfAssignable { get; set; }

    /// <inheritdoc />
    public virtual Guid Id { get; set; }

    /// <summary>
    /// Gets or sets name of the category.
    /// </summary>
    public virtual string Name { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the id of the guild the category was created in.
    /// </summary>
    public virtual ulong GuildId { get; set; }

    /// <summary>
    /// Gets or sets the id of the category.
    /// </summary>
    public virtual ulong CategoryId { get; set; }

    /// <summary>
    /// Gets or sets the id of the role.
    /// </summary>
    public virtual ulong RoleId { get; set; }

    /// <summary>
    /// Gets or sets the ip associated with the category.
    /// </summary>
    public virtual string? Ip { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the connection string should be resolved when queried with <see cref="RetrieveIpAsync"/>.
    /// </summary>
    public virtual bool ResolveIpOnQuery { get; set; }

    /// <summary>
    /// Gets or sets the related steam game id.
    /// </summary>
    public virtual int GameId { get; set; }

    /// <summary>
    /// Returns the stored server address or resolves its host name when configured.
    /// </summary>
    /// <returns>
    /// A task that returns the stored address or first resolved IP address, or <see langword="null"/> when the address
    /// is absent or DNS lookup fails.
    /// </returns>
    public virtual async Task<string?> RetrieveIpAsync()
    {
        if (Ip is null)
            return null;

        if (!ResolveIpOnQuery)
            return Ip;

        try
        {
            IPAddress[] addresses = await Dns.GetHostAddressesAsync(Ip);
            return addresses[0].ToString();
        }
        catch (SocketException)
        {
            return null;
        }
    }
}
