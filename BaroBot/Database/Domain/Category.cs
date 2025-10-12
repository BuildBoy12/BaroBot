// -----------------------------------------------------------------------
// <copyright file="Category.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

using BaroBot.Services.API;

namespace BaroBot.Services.Domain;

using System.Net;
using System.Net.Sockets;
using BaroBot.API;
using Services.API;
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
    /// /// <param name="gameId">The id of the steam game.</param>
    public Category(SocketCategoryChannel category, IRole role, int gameId)
    {
        Name = category.Name;
        GuildId = category.Guild.Id;
        CategoryId = category.Id;
        RoleId = role.Id;
        GameId = gameId;
    }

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
    /// Returns a connection string using the properties of the ip.
    /// </summary>
    /// <returns>A <see cref="Task{TResult}"/> representing the result of the asynchronous operation.</returns>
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

    /// <summary>
    /// Deletes the category.
    /// </summary>
    /// <param name="client">An instance of the current <see cref="DiscordSocketClient"/>.</param>
    /// <returns>A value indicating whether the category was successfully deleted.</returns>
    public virtual async Task<bool> Delete(DiscordSocketClient client)
    {
        SocketGuild? guild = client.GetGuild(GuildId);
        if (guild is null)
        {
            Log.Warn($"Guild not found while deleting category '{Name}'");
            return false;
        }

        SocketCategoryChannel? category = guild.GetCategoryChannel(CategoryId);
        SocketRole? role = guild.GetRole(RoleId);

        if (category is null || role is null)
        {
            Log.Warn($"Category or role not found while deleting category '{Name}'");
            return false;
        }

        foreach (SocketGuildChannel channel in category.Channels)
            await channel.DeleteAsync();

        await category.DeleteAsync();
        await role.DeleteAsync();
        return true;
    }
}