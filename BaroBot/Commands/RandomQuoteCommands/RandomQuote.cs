// -----------------------------------------------------------------------
// <copyright file="RandomQuote.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Commands.RandomQuoteCommands;

using BaroBot.Services;
using Discord;
using Discord.Interactions;
using Discord.WebSocket;
using Microsoft.Extensions.Logging;

/// <summary>
/// Contains the RandomQuote command.
/// </summary>
[RequireContext(ContextType.Guild)]
[Group("randomquote", "Draw a random message from channels you can read")]
public partial class RandomQuote : InteractionModuleBase<SocketInteractionContext>
{
    private readonly DatabaseService _database;
    private readonly MessageCachingService _messages;
    private readonly ILogger<RandomQuote> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="RandomQuote"/> class.
    /// </summary>
    /// <param name="database">An instance of the <see cref="DatabaseService"/> class.</param>
    /// <param name="messages">The shared message index.</param>
    /// <param name="logger">The host logger for structured operational events.</param>
    public RandomQuote(DatabaseService database, MessageCachingService messages, ILogger<RandomQuote> logger)
    {
        _logger = logger;
        _database = database;
        _messages = messages;
    }

    /// <summary>
    /// Checks the channel type, guild, registration and effective history permissions for a quote.
    /// </summary>
    /// <param name="channel">The candidate text or announcement channel.</param>
    /// <param name="caller">The member requesting the quote.</param>
    /// <param name="categories">The registered category IDs in the current guild.</param>
    /// <returns>
    /// <see langword="true"/> if the channel is registered or public and both the caller and bot can read it,
    /// otherwise <see langword="false"/>.
    /// </returns>
    private static bool Eligible(SocketTextChannel channel, SocketGuildUser caller, HashSet<ulong> categories)
    {
        if (channel.Guild.Id != caller.Guild.Id ||
            channel.GetChannelType() is not (ChannelType.Text or ChannelType.News))
            return false;

        bool registered = channel.CategoryId is ulong parent && categories.Contains(parent);
        return (registered || GuildPolicy.PublicHistory(channel)) &&
               CanRead(caller, channel) && CanRead(channel.Guild.CurrentUser, channel);
    }

    /// <summary>
    /// Checks the effective permissions needed to read a channel’s message history.
    /// </summary>
    /// <param name="user">The member whose permissions to evaluate.</param>
    /// <param name="channel">The channel containing the messages.</param>
    /// <returns>
    /// <see langword="true"/> if the member can view the channel and read its history, otherwise
    /// <see langword="false"/>.
    /// </returns>
    private static bool CanRead(SocketGuildUser user, SocketTextChannel channel)
    {
        ChannelPermissions permissions = user.GetPermissions(channel);
        return permissions.ViewChannel && permissions.ReadMessageHistory;
    }
}
