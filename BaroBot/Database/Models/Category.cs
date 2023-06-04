// -----------------------------------------------------------------------
// <copyright file="Category.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Database.Models;

using System.Net;
using System.Net.Sockets;
using BaroBot.API;
using BaroBot.Database.API;
using Discord;
using Discord.Rest;
using Discord.WebSocket;

/// <summary>
/// Represents a generated category.
/// </summary>
[Serializable]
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
    public string Name { get; set; } = string.Empty;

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

    /// <summary>
    /// Gets or sets the ip associated with the category.
    /// </summary>
    public Ip? ServerIp { get; set; }

    /// <summary>
    /// Deletes the category.
    /// </summary>
    /// <param name="client">An instance of the current <see cref="DiscordSocketClient"/>.</param>
    /// <returns>A value indicating whether the category was successfully deleted.</returns>
    public async Task<bool> Delete(DiscordSocketClient client)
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

    /// <summary>
    /// Represents an IP to be directly associated with a category.
    /// </summary>
    public class Ip
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="Ip"/> class.
        /// </summary>
        public Ip()
        {
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="Ip"/> class.
        /// </summary>
        /// <param name="address"><inheritdoc cref="Address"/></param>
        /// <param name="domain"><inheritdoc cref="Domain"/></param>
        /// <param name="resolveDomainOnQuery"><inheritdoc cref="ResolveDomainOnQuery"/></param>
        public Ip(string address, string? domain, bool resolveDomainOnQuery)
        {
            Address = address;
            Domain = domain;
            ResolveDomainOnQuery = resolveDomainOnQuery;
        }

        /// <summary>
        /// Gets or sets the address.
        /// </summary>
        public string? Address { get; set; }

        /// <summary>
        /// Gets or sets the domain name.
        /// </summary>
        public string? Domain { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether the ip address should be presented when a domain is present.
        /// </summary>
        public bool ResolveDomainOnQuery { get; set; }

        /// <summary>
        /// Returns a connection string using the properties of the ip.
        /// </summary>
        /// <returns>A <see cref="Task{TResult}"/> representing the result of the asynchronous operation.</returns>
        public async Task<string?> RetrieveConnectionStringAsync()
        {
            if (string.IsNullOrEmpty(Domain))
                return Address;

            if (!ResolveDomainOnQuery)
                return Domain;

            try
            {
                IPAddress[] addresses = await Dns.GetHostAddressesAsync(Domain);
                return addresses[0].ToString();
            }
            catch (SocketException)
            {
                return null;
            }
        }

        /// <inheritdoc />
        public override string? ToString() => string.IsNullOrEmpty(Domain) ? Address : $"{Domain} ({Address})";
    }
}