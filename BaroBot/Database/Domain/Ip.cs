// -----------------------------------------------------------------------
// <copyright file="Ip.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Database.Domain;

using System.Net;
using System.Net.Sockets;
using BaroBot.Database.API;

/// <summary>
/// Represents an IP to be directly associated with a category.
/// </summary>
public class Ip : IDatabaseEntity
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
    /// <param name="connectionString"><inheritdoc cref="ConnectionString"/></param>
    /// <param name="resolveOnQuery"><inheritdoc cref="ResolveOnQuery"/></param>
    public Ip(string connectionString, bool resolveOnQuery)
    {
        ConnectionString = connectionString;
        ResolveOnQuery = resolveOnQuery;
    }

    /// <inheritdoc/>
    public Guid Id { get; set; }

    /// <summary>
    /// Gets or sets the address to connect to.
    /// </summary>
    public string? ConnectionString { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the connection string should be resolved when queried with <see cref="RetrieveConnectionStringAsync"/>.
    /// </summary>
    public bool ResolveOnQuery { get; set; }

    /// <summary>
    /// Returns a connection string using the properties of the ip.
    /// </summary>
    /// <returns>A <see cref="Task{TResult}"/> representing the result of the asynchronous operation.</returns>
    public async Task<string?> RetrieveConnectionStringAsync()
    {
        if (ConnectionString is null)
            return null;

        if (!ResolveOnQuery)
            return ConnectionString;

        try
        {
            IPAddress[] addresses = await Dns.GetHostAddressesAsync(ConnectionString);
            return addresses[0].ToString();
        }
        catch (SocketException)
        {
            return null;
        }
    }
}