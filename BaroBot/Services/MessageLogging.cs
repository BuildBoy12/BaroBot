// -----------------------------------------------------------------------
// <copyright file="MessageLogging.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the CC BY-SA 3.0 license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Services
{
    using System.Threading.Tasks;
    using Discord;
    using Discord.WebSocket;

    /// <summary>
    /// Handles message logging.
    /// </summary>
    public class MessageLogging
    {
        private readonly DiscordSocketClient discord;
        private readonly Config config;
        private SocketTextChannel logChannel;

        /// <summary>
        /// Initializes a new instance of the <see cref="MessageLogging"/> class.
        /// </summary>
        /// <param name="discord">An instance of the <see cref="DiscordSocketClient"/> class.</param>
        /// <param name="config">An instance of the <see cref="Config"/> class.</param>
        public MessageLogging(DiscordSocketClient discord, Config config)
        {
            this.discord = discord;
            this.config = config;
            discord.MessageDeleted += OnMessageDeleted;
            discord.MessageUpdated += OnMessageUpdated;
        }

        private async Task OnMessageDeleted(Cacheable<IMessage, ulong> message, Cacheable<IMessageChannel, ulong> channel)
        {
            if (RefreshChannel())
                await SendLogMessage("Message Deleted", $"Author: {(await message.GetOrDownloadAsync()).Author.Mention}\nMessage: {(await message.GetOrDownloadAsync()).Content}\nChannel: <#{(await channel.GetOrDownloadAsync()).Id}>", Color.DarkOrange);
        }

        private async Task OnMessageUpdated(Cacheable<IMessage, ulong> before, SocketMessage after, ISocketMessageChannel channel)
        {
            if (RefreshChannel() && (await before.GetOrDownloadAsync()).Content != after.Content)
                await SendLogMessage("Message Edited", $"Author: {(await before.GetOrDownloadAsync()).Author.Mention}\nOriginal: {(await before.GetOrDownloadAsync()).Content}\nEdited: {after.Content}\nChannel: <#{channel.Id}>", Color.Orange);
        }

        private async Task SendLogMessage(string title, string description, Color color) => await logChannel.SendMessageAsync(embed: await CreateBasicEmbed(title, description, color));

        private async Task<Embed> CreateBasicEmbed(string title, string description, Color color)
        {
            return await Task.Run(() => new EmbedBuilder().WithTitle(title).WithDescription(description).WithColor(color).WithCurrentTimestamp().Build());
        }

        private bool RefreshChannel()
        {
            if (logChannel != null)
                return true;

            SocketGuild guild = discord.GetGuild(config.MessageLogging.GuildId);
            SocketGuildChannel channel = guild?.GetChannel(config.MessageLogging.ChannelId);
            if (channel == null)
            {
                Logger.Error("Could not get message logging channel.");
                return false;
            }

            logChannel = (SocketTextChannel)channel;
            return true;
        }
    }
}