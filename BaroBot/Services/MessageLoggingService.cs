// -----------------------------------------------------------------------
// <copyright file="MessageLoggingService.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Services;

using System.Text;
using BaroBot.API;
using BaroBot.Database;
using BaroBot.Database.Collections;
using BaroBot.Database.Models;
using Discord;
using Discord.WebSocket;

/// <summary>
/// Handles logging of edited or deleted discord messages.
/// </summary>
public class MessageLoggingService
{
    private readonly Dictionary<ulong, ITextChannel> channelCache = new();
    private readonly GuildConfigurationCollection configCollection;
    private readonly diff_match_patch diffPatch = new();

    /// <summary>
    /// Initializes a new instance of the <see cref="MessageLoggingService"/> class.
    /// </summary>
    /// <param name="database">An instance of the <see cref="Database"/> class.</param>
    /// <param name="discord">An instance of the <see cref="DiscordSocketClient"/> class.</param>
    public MessageLoggingService(Database database, DiscordSocketClient discord)
    {
        configCollection = database.GetCollection<GuildConfigurationCollection>();
        discord.MessageDeleted += OnMessageDeleted;
        discord.MessageUpdated += OnMessageUpdated;
    }

    private static string BuildAttachmentsMessage(IReadOnlyCollection<IAttachment> attachments)
    {
        if (attachments.Count == 0)
            return "None";

        StringBuilder stringBuilder = new StringBuilder().AppendLine();

        int index = 0;
        foreach (IAttachment attachment in attachments)
            stringBuilder.Append(++index).Append(". ").Append($"[{attachment.Filename}]").AppendLine($"({attachment.ProxyUrl})");

        return stringBuilder.ToString().TrimEnd();
    }

    private async Task OnMessageDeleted(Cacheable<IMessage, ulong> message, Cacheable<IMessageChannel, ulong> channel)
    {
        if (channel.Value is not SocketGuildChannel guildChannel)
            return;

        IMessage deletedMessage = await message.GetOrDownloadAsync();
        await SendLogMessage(guildChannel.Guild, "Message Deleted", $"Author: {deletedMessage.Author.Mention}\nMessage: {deletedMessage.Content}\nAttachments: {BuildAttachmentsMessage(deletedMessage.Attachments)}\nChannel: {MentionUtils.MentionChannel(deletedMessage.Channel.Id)}", Color.DarkOrange);
    }

    private async Task OnMessageUpdated(Cacheable<IMessage, ulong> before, SocketMessage after, ISocketMessageChannel channel)
    {
        if (channel is not SocketGuildChannel guildChannel)
            return;

        IMessage beforeMessage = await before.GetOrDownloadAsync();
        if (beforeMessage.Content != after.Content)
        {
            var formattedDiffs = diffPatch.FormatDiffs(beforeMessage.Content.Strip(), after.Content.Strip());
            await SendLogMessage(guildChannel.Guild, "Message Edited", $"Author: {beforeMessage.Author.Mention}\nOriginal: {formattedDiffs.Previous}\nEdited: {formattedDiffs.Current}\nChannel: {MentionUtils.MentionChannel(channel.Id)}\n[Go To Message]({beforeMessage.GetJumpUrl()})", Color.Orange);
        }
    }

    private async Task SendLogMessage(SocketGuild guild, string title, string description, Color color)
    {
        if (GetChannel(guild) is not ITextChannel textChannel)
            return;

        Embed embed = new EmbedBuilder()
            .WithTitle(title)
            .WithDescription(description)
            .WithColor(color)
            .WithCurrentTimestamp()
            .Build();

        await textChannel.SendMessageAsync(embed: embed);
    }

    private ITextChannel? GetChannel(SocketGuild guild)
    {
        GuildConfig config = configCollection.GetOrCreate(guild);
        if (config.LogChannelId == 0)
            return null;

        if (channelCache.TryGetValue(guild.Id, out ITextChannel? textChannel) &&
            textChannel.Id == config.LogChannelId)
            return textChannel;

        if (guild.GetChannel(config.LogChannelId) is not SocketTextChannel channel)
            return null;

        channelCache[guild.Id] = channel;
        return channel;
    }
}