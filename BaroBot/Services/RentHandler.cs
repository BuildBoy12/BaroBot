// -----------------------------------------------------------------------
// <copyright file="RentHandler.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the CC BY-SA 3.0 license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Services
{
    using System.Linq;
    using System.Threading.Tasks;
    using BaroBot.API.Renting;
    using Discord;
    using Discord.Rest;
    using Discord.WebSocket;

    /// <summary>
    /// Handles the creation and deletion of rented channels.
    /// </summary>
    public class RentHandler
    {
        private readonly Config config;
        private readonly DiscordSocketClient discord;

        /// <summary>
        /// Initializes a new instance of the <see cref="RentHandler"/> class.
        /// </summary>
        /// <param name="discord">An instance of the <see cref="DiscordSocketClient"/> class.</param>
        /// <param name="config">An instance of the <see cref="Config"/> class.</param>
        public RentHandler(DiscordSocketClient discord, Config config)
        {
            this.discord = discord;
            this.config = config;
            discord.UserVoiceStateUpdated += OnUserVoiceStateUpdated;
            discord.ChannelDestroyed += OnChannelDestroyed;
        }

        private async Task OnUserVoiceStateUpdated(SocketUser user, SocketVoiceState oldState, SocketVoiceState newState)
        {
            RentedChannel rentedChannel = RentedChannel.Get(oldState.VoiceChannel);
            if (rentedChannel != null && oldState.VoiceChannel.Users.Count == 0)
                await rentedChannel.DeleteAsync();

            RentGenerator rentGenerator = RentGenerator.Get(newState.VoiceChannel);
            if (rentGenerator != null)
                await GenerateNew(user, newState.VoiceChannel);
        }

        private async Task OnChannelDestroyed(SocketChannel socketChannel)
        {
            RentedChannel rentedChannel = RentedChannel.Get(socketChannel);
            if (rentedChannel != null)
                await rentedChannel.DeleteAsync();

            RentGenerator rentGenerator = RentGenerator.Get(socketChannel);
            if (rentGenerator != null)
                await rentGenerator.DeleteAsync();
        }

        private async Task GenerateNew(SocketUser user, IVoiceChannel voiceChannel)
        {
            if (RentedChannel.Get(user) != null)
                return;

            SocketGuild guild = Bot.Client.GetGuild(voiceChannel.GuildId);
            if (guild == null)
            {
                Logger.Error("Unable to find guild!");
                return;
            }

            SocketGuildUser guildUser = (SocketGuildUser)user;
            string name = GenerateChannelName().Replace("$Name", guildUser.Nickname ?? guildUser.Username);
            RestVoiceChannel channel = await guild.CreateVoiceChannelAsync(name, channel =>
            {
                channel.CategoryId = voiceChannel.CategoryId;
                channel.Position = voiceChannel.Position;
                channel.PermissionOverwrites = voiceChannel.PermissionOverwrites.ToList();
            });

            await guildUser.ModifyAsync(properties => properties.Channel = channel);
            RentedChannel.Add(channel, user);
        }

        private string GenerateChannelName()
        {
            if (config.Renting.Names.Length == 0)
                return "$Name's Room";

            return config.Renting.Names[Bot.Random.Next(config.Renting.Names.Length)];
        }
    }
}