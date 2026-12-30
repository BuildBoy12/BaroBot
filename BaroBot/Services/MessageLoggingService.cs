// -----------------------------------------------------------------------
// <copyright file="MessageLoggingService.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Services;

using BaroBot.API;
using BaroBot.Database.Domain;
using Discord;
using Discord.WebSocket;
using Microsoft.Extensions.Hosting;

/// <summary>
/// Logs only to a configured, private, bot-writable destination.
/// </summary>
/// <param name="database">An instance of the <see cref="DatabaseService"/> class.</param>
/// <param name="discord">An instance of the <see cref="DiscordSocketClient"/> class.</param>
public sealed class MessageLoggingService(DatabaseService database, DiscordSocketClient discord) : IHostedService
{
    /// <inheritdoc />
    public Task StartAsync(CancellationToken cancellationToken)
    {
        discord.MessageDeleted += OnMessageDeleted;
        discord.MessageUpdated += OnMessageUpdated;
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task StopAsync(CancellationToken cancellationToken)
    {
        discord.MessageDeleted -= OnMessageDeleted;
        discord.MessageUpdated -= OnMessageUpdated;
        return Task.CompletedTask;
    }

    /// <summary>
    /// Truncates a string to fit within Discord's embed description length limit while preserving UTF-16 surrogate pairs.
    /// </summary>
    /// <param name="value">The string to fit within the embed description length limit.</param>
    /// <returns>
    /// The original string if its length does not exceed 4096 UTF-16 code units,
    /// or a truncated string ending with an ellipsis otherwise.
    /// </returns>
    internal static string Fit(string value)
    {
        if (value.Length <= 4096)
            return value;

        int length = char.IsHighSurrogate(value[4094]) ? 4094 : 4095;
        return value[..length] + "…";
    }

    /// <summary>
    /// Determines whether a text channel satisfies the privacy and permission requirements for message logging.
    /// </summary>
    /// <param name="channel">The text channel to evaluate as a potential logging destination.</param>
    /// <returns>
    /// <see langword="true"/> if the channel explicitly denies visibility to <c>@everyone</c>,
    /// restricts explicit visibility grants to the bot, administrators, and server managers,
    /// and permits the bot to view the channel, send messages, and embed links,
    /// or <see langword="false"/> otherwise.
    /// </returns>
    internal static bool ValidDestination(SocketTextChannel channel)
    {
        if (channel.GetChannelType() != ChannelType.Text ||
            channel.GetPermissionOverwrite(channel.Guild.EveryoneRole)?.ViewChannel != PermValue.Deny)
            return false;

        // An everyone deny alone still permits a broad member-role allow.
        foreach (var rule in channel.PermissionOverwrites)
        {
            if (rule.Permissions.ViewChannel != PermValue.Allow || rule.TargetId == channel.Guild.CurrentUser.Id)
                continue;

            GuildPermissions? recipient = rule.TargetType == PermissionTarget.Role
                ? channel.Guild.GetRole(rule.TargetId)?.Permissions
                : channel.Guild.GetUser(rule.TargetId)?.GuildPermissions;
            if (recipient is not { } grants || !(grants.Administrator || grants.ManageGuild))
                return false;
        }

        var permissions = channel.Guild.CurrentUser.GetPermissions(channel);
        return permissions is { ViewChannel: true, SendMessages: true, EmbedLinks: true };
    }

    private Task OnMessageDeleted(Cacheable<IMessage, ulong> message, Cacheable<IMessageChannel, ulong> channel)
    {
        if (!channel.HasValue || channel.Value is not SocketGuildChannel source)
            return Task.CompletedTask;

        string body = message.HasValue && message.Value is { } old
            ? $"Author {old.Author.Mention}\n{old.Content}"
            : $"Message {message.Id} was outside the socket cache.";
        return SendAsync(source, "Message deleted", body, Color.DarkOrange);
    }

    private Task OnMessageUpdated(Cacheable<IMessage, ulong> before, SocketMessage after, ISocketMessageChannel channel)
    {
        if (channel is not SocketGuildChannel source)
            return Task.CompletedTask;
        if (!before.HasValue || before.Value is not { } old)
            return SendAsync(source, "Message updated", $"No earlier content cached. {after.GetJumpUrl()}", Color.Orange);
        if (old.Content == after.Content)
            return Task.CompletedTask;

        var (previous, current) = StringDiff.Formatted(old.Content.Strip(), after.Content.Strip());
        return SendAsync(source, "Message edited", $"{after.Author.Mention} · [Original post]({after.GetJumpUrl()})\nBefore\n{previous}\nAfter\n{current}", Color.Orange);
    }

    private async Task SendAsync(SocketGuildChannel source, string title, string body, Color color)
    {
        try
        {
            var config = await database.FetchOneAsync<GuildConfig>(c => c.GuildId == source.Guild.Id);
            if (config is null || config.LogChannelId == 0 || source.Id == config.LogChannelId ||
                source.Guild.GetTextChannel(config.LogChannelId) is not { } target || !ValidDestination(target))
                return;

            var embed = new EmbedBuilder().WithTitle(title)
                .WithDescription(Fit($"<#{source.Id}>\n{body}")).WithColor(color).WithCurrentTimestamp().Build();
            await target.SendMessageAsync(embed: embed, allowedMentions: AllowedMentions.None);
        }
        catch (Exception exception)
        {
            Log.Error($"Log delivery failed in guild {source.Guild.Id} ({exception.GetType().Name}).");
        }
    }
}
