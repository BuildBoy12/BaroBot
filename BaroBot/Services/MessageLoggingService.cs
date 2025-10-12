// -----------------------------------------------------------------------
// <copyright file="MessageLoggingService.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Services;

using System.Text;
using BaroBot.API;
using BaroBot.Database.Domain;
using Discord;
using Discord.WebSocket;
using Microsoft.Extensions.Hosting;

/// <summary>
/// Handles logging of edited or deleted discord messages.
/// </summary>
public class MessageLoggingService : IHostedService
{
    private readonly Dictionary<ulong, ITextChannel> _channelCache = new();
    private readonly DatabaseService _database;
    private readonly DiscordSocketClient _discord;

    /// <summary>
    /// Initializes a new instance of the <see cref="MessageLoggingService"/> class.
    /// </summary>
    /// <param name="database">An instance of the <see cref="DatabaseService"/> class.</param>
    /// <param name="discord">An instance of the <see cref="DiscordSocketClient"/> class.</param>
    public MessageLoggingService(DatabaseService database, DiscordSocketClient discord)
    {
        _database = database;
        _discord = discord;
    }

    /// <inheritdoc />
    public Task StartAsync(CancellationToken cancellationToken)
    {
        _discord.MessageDeleted += OnMessageDeleted;
        _discord.MessageUpdated += OnMessageUpdated;

        Log.Info("Started MessageLogging Service");
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task StopAsync(CancellationToken cancellationToken)
    {
        _discord.MessageDeleted -= OnMessageDeleted;
        _discord.MessageUpdated -= OnMessageUpdated;

        Log.Info("Stopped MessageLogging Service");
        return Task.CompletedTask;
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
            (string previous, string current) = StringDiff.Formatted(beforeMessage.Content.Strip(), after.Content.Strip());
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

    private async Task<ITextChannel?> GetChannel(SocketGuild guild)
    {
        GuildConfig? config = await _database.FetchOneAsync<GuildConfig>(config => config.GuildId == guild.Id);
        if (config is null)
        {
            config = new GuildConfig(guild);
            await _database.SaveAsync(config);
        }

        if (config.LogChannelId == 0)
            return null;

        if (_channelCache.TryGetValue(guild.Id, out ITextChannel? textChannel) &&
            textChannel.Id == config.LogChannelId)
            return textChannel;

        if (guild.GetChannel(config.LogChannelId) is not SocketTextChannel channel)
            return null;

        _channelCache[guild.Id] = channel;
        return channel;
    }
}