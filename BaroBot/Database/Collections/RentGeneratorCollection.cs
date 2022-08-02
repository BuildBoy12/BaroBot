// -----------------------------------------------------------------------
// <copyright file="RentGeneratorCollection.cs" company="Build">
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
/// A <see cref="DatabaseCollection{T}"/> of <see cref="RentGenerator"/>.
/// </summary>
public class RentGeneratorCollection : DatabaseCollection<RentGenerator>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="RentGeneratorCollection"/> class.
    /// </summary>
    /// <param name="database">The instance of <see cref="LiteDatabase"/> containing the Collection.</param>
    public RentGeneratorCollection(LiteDatabase database)
        : base(database)
    {
    }

    /// <summary>
    /// Gets a rent generator that matches the specified channel.
    /// </summary>
    /// <param name="channel">The channel to query.</param>
    /// <returns>The found rent generator, or <see langword="null"/> if a match is not found.</returns>
    public RentGenerator? Get(SocketChannel? channel)
    {
        if (channel == null)
            return null;

        return Collection.FindOne(rentGenerator => rentGenerator.ChannelId == channel.Id);
    }

    /// <inheritdoc cref="ILiteCollection{T}.FindAll"/>
    public IEnumerable<RentGenerator> FindAll() => Collection.FindAll();
}