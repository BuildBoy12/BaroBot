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
using BaroBot.Database.Domain;
using Discord;
using Discord.WebSocket;

/// <summary>
/// Handles logging of edited or deleted discord messages.
/// </summary>
public class MessageLoggingService
{
    private readonly Dictionary<ulong, ITextChannel> channelCache = new();
    private readonly diff_match_patch diffPatch = new();
    private readonly Database database;

    /// <summary>
    /// Initializes a new instance of the <see cref="MessageLoggingService"/> class.
    /// </summary>
    /// <param name="database">An instance of the <see cref="Database"/> class.</param>
    /// <param name="discord">An instance of the <see cref="DiscordSocketClient"/> class.</param>
    public MessageLoggingService(Database database, DiscordSocketClient discord)
    {
        this.database = database;
        discord.MessageDeleted += OnMessageDeleted;
        discord.MessageUpdated += OnMessageUpdated;
    }

    private static async Task<string?> BuildAttachmentsMessage(IMessage message, SocketGuildChannel channel)
    {
        if (message.Attachments.Count == 0)
            return null;

        List<(string Name, string Url)> urls = await SetupAttachments(message, channel);
        if (urls.Count == 0)
            return null;

        StringBuilder stringBuilder = new StringBuilder().AppendLine();

        int index = 0;
        foreach ((string name, string url) in urls)
            stringBuilder.Append(++index).Append(". ")
                .Append($"[{name}]").AppendLine($"({url})");

        return stringBuilder.ToString().TrimEnd();
    }

    private static async Task<List<(string Name, string Url)>> SetupAttachments(IMessage message, SocketGuildChannel channel)
    {
        return new List<(string Name, string Url)>();

        // Temporarily Disabled
        /* try
        {
            const string fileServerPath = "/fileserver/attachments";

            List<(string Name, string Url)> urls = new();
            if (!Directory.Exists(fileServerPath))
                Directory.CreateDirectory(fileServerPath);

            using HttpClient client = new HttpClient();
            foreach (var attachment in message.Attachments)
            {
                using HttpResponseMessage result = await client.GetAsync(attachment.ProxyUrl);
                await using Stream stream = await result.Content.ReadAsStreamAsync();

                string idPath = Path.Combine(channel.Guild.Id.ToString(), channel.Id.ToString(), message.Id.ToString());
                string directory = Path.Combine(fileServerPath, idPath);
                if (!Directory.Exists(directory))
                    Directory.CreateDirectory(directory);

                string path = Path.Combine(directory, attachment.Filename);
                await using FileStream fileStream = new FileStream(path, FileMode.Create);
                await stream.CopyToAsync(fileStream);

                urls.Add((attachment.Filename, $"https://attachments.barobot.net/{idPath}/{attachment.Filename}"));
            }

            return urls;
        }
        catch (Exception e)
        {
            Log.Error(e);
            return new List<(string Name, string Url)>();
        } */
    }

    private async Task OnMessageDeleted(Cacheable<IMessage, ulong> message, Cacheable<IMessageChannel, ulong> channel)
    {
        if (channel.Value is not SocketGuildChannel guildChannel)
            return;

        IMessage deletedMessage = await message.GetOrDownloadAsync();

        // TODO: Remove when attachment storage is updated
        if (string.IsNullOrEmpty(deletedMessage.Content))
            return;

        StringBuilder messageBuilder = new StringBuilder();
        messageBuilder.Append("Author: ").AppendLine(deletedMessage.Author.Mention)
            .Append("Message: ").AppendLine(deletedMessage.Content);

        string? attachments = await BuildAttachmentsMessage(deletedMessage, guildChannel);
        if (attachments is not null)
            messageBuilder.Append("Attachments: ").AppendLine(attachments);

        messageBuilder.Append("Channel ").AppendLine(MentionUtils.MentionChannel(deletedMessage.Channel.Id));
        await SendLogMessage(guildChannel.Guild, "Message Deleted", messageBuilder.ToString(), Color.DarkOrange);
    }

    private async Task OnMessageUpdated(Cacheable<IMessage, ulong> before, SocketMessage after, ISocketMessageChannel channel)
    {
        if (channel is not SocketGuildChannel guildChannel)
            return;

        IMessage beforeMessage = await before.GetOrDownloadAsync();
        if (beforeMessage.Content != after.Content)
        {
            (string previous, string current) = diffPatch.FormatDiffs(beforeMessage.Content.Strip(), after.Content.Strip());
            StringBuilder messageBuilder = new StringBuilder();
            messageBuilder.Append("Author: ").AppendLine(beforeMessage.Author.Mention)
                .Append("Original: ").AppendLine(previous)
                .Append("Edited: ").AppendLine(current)
                .Append("Channel: ").AppendLine(MentionUtils.MentionChannel(channel.Id))
                .Append("[Go To Message](").Append(beforeMessage.GetJumpUrl()).Append(')');

            await SendLogMessage(guildChannel.Guild, "Message Edited", messageBuilder.ToString(), Color.Orange);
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
        GuildConfig? config = database.FetchOne<GuildConfig>(config => config.GuildId == guild.Id);
        if (config is null)
        {
            config = new GuildConfig(guild);
            database.Save(config);
        }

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