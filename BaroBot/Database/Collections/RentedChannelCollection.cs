// -----------------------------------------------------------------------
// <copyright file="RentedChannelCollection.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Database.Collections;

using BaroBot.Database.API;
using BaroBot.Database.Models;
using Discord.WebSocket;
using LiteDB;

/// <summary>
/// A <see cref="DatabaseCollection{T}"/> of <see cref="RentedChannel"/>s.
/// </summary>
public class RentedChannelCollection : DatabaseCollection<RentedChannel>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="RentedChannelCollection"/> class.
    /// </summary>
    /// <param name="database">The instance of <see cref="LiteDatabase"/> containing the Collection.</param>
    public RentedChannelCollection(LiteDatabase database)
        : base(database)
    {
    }

    /// <summary>
    /// Gets a rented channel that matches the specified channel.
    /// </summary>
    /// <param name="channel">The channel to query.</param>
    /// <returns>The found rented channel, or <see langword="null"/> if a match is not found.</returns>
    public RentedChannel? Get(SocketChannel? channel)
    {
        if (channel == null)
            return null;

        return Collection.FindOne(rentedChannel => rentedChannel.ChannelId == channel.Id);
    }

    /// <inheritdoc cref="ILiteCollection{T}.FindAll"/>
    public IEnumerable<RentedChannel> FindAll() => Collection.FindAll();
}