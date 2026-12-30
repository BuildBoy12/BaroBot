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

/// <summary>
/// Contains the RandomQuote command.
/// </summary>
[RequireContext(ContextType.Guild)]
[Group("randomquote", "Draw a random message from channels you can read")]
public partial class RandomQuote : InteractionModuleBase<SocketInteractionContext>
{
    private readonly DatabaseService _database;
    private readonly MessageCachingService _messages;

    /// <summary>
    /// Initializes a new instance of the <see cref="RandomQuote"/> class.
    /// </summary>
    /// <param name="database">An instance of the <see cref="DatabaseService"/> class.</param>
    /// <param name="messages">The shared message index.</param>
    public RandomQuote(DatabaseService database, MessageCachingService messages)
    {
        _database = database;
        _messages = messages;
    }

    private static bool Eligible(SocketTextChannel channel, SocketGuildUser caller, HashSet<ulong> categories)
    {
        if (channel.Guild.Id != caller.Guild.Id ||
            channel.GetChannelType() is not (ChannelType.Text or ChannelType.News))
            return false;

        bool registered = channel.CategoryId is ulong parent && categories.Contains(parent);
        return (registered || PublicHistory(channel)) &&
               CanRead(caller, channel) && CanRead(channel.Guild.CurrentUser, channel);
    }

    private static bool CanRead(SocketGuildUser user, SocketTextChannel channel)
    {
        ChannelPermissions permissions = user.GetPermissions(channel);
        return permissions.ViewChannel && permissions.ReadMessageHistory;
    }

    private static bool PublicHistory(SocketTextChannel channel)
    {
        SocketRole everyone = channel.Guild.EveryoneRole;
        OverwritePermissions? overwrite = channel.GetPermissionOverwrite(everyone);
        return Resolve(overwrite?.ViewChannel, everyone.Permissions.ViewChannel) &&
               Resolve(overwrite?.ReadMessageHistory, everyone.Permissions.ReadMessageHistory) &&
               !channel.PermissionOverwrites.Any(rule =>
                   rule.TargetId != everyone.Id &&
                   (rule.Permissions.ViewChannel == PermValue.Deny ||
                    rule.Permissions.ReadMessageHistory == PermValue.Deny));
    }

    private static bool Resolve(PermValue? overwrite, bool inherited) => overwrite switch
    {
        PermValue.Allow => true,
        PermValue.Deny => false,
        _ => inherited,
    };
}