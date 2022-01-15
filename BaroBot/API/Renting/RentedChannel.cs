// -----------------------------------------------------------------------
// <copyright file="RentedChannel.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the CC BY-SA 3.0 license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.API.Renting
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Threading.Tasks;
    using Discord;
    using Discord.Rest;
    using Discord.WebSocket;
    using Newtonsoft.Json;

    /// <summary>
    /// Represents a temporary voice channel.
    /// </summary>
    [Serializable]
    public class RentedChannel
    {
        private const string FileName = "RentedChannels.json";

        private static readonly OverwritePermissions DefaultPermissions =
            new OverwritePermissions(
                viewChannel: PermValue.Allow,
                manageChannel: PermValue.Allow,
                connect: PermValue.Allow,
                speak: PermValue.Allow,
                moveMembers: PermValue.Allow,
                stream: PermValue.Allow,
                manageRoles: PermValue.Allow);

        private static List<RentedChannel> channels;

        /// <summary>
        /// Initializes a new instance of the <see cref="RentedChannel"/> class.
        /// </summary>
        public RentedChannel()
        {
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="RentedChannel"/> class.
        /// </summary>
        /// <param name="channel">The channel to be considered as rented.</param>
        /// <param name="socketUser">The owner of the channel.</param>
        private RentedChannel(IVoiceChannel channel, SocketUser socketUser)
        {
            ChannelId = channel.Id;
            GuildId = channel.GuildId;
            OwnerId = socketUser.Id;
        }

        /// <summary>
        /// Gets or sets the id of the channel.
        /// </summary>
        public ulong ChannelId { get; set; }

        /// <summary>
        /// Gets or sets the id of the guild that the channel resides in.
        /// </summary>
        public ulong GuildId { get; set; }

        /// <summary>
        /// Gets or sets the id of the owner.
        /// </summary>
        public ulong OwnerId { get; set; }

        /// <summary>
        /// Reads all categories from file.
        /// </summary>
        public static void Read()
        {
            if (!File.Exists(FileName))
                File.Create(FileName).Close();

            channels = JsonConvert.DeserializeObject<List<RentedChannel>>(File.ReadAllText(FileName)) ?? new List<RentedChannel>();
        }

        /// <summary>
        /// Writes all cached categories to file.
        /// </summary>
        public static void Write()
        {
            if (!File.Exists(FileName))
                File.Create(FileName).Close();

            File.WriteAllText(FileName, JsonConvert.SerializeObject(channels));
        }

        /// <summary>
        /// Adds a new persistant channel to track.
        /// </summary>
        /// <param name="voiceChannel">The channel to save.</param>
        /// <param name="socketUser">The owner of the rented channel.</param>
        public static void Add(RestVoiceChannel voiceChannel, SocketUser socketUser)
        {
            channels.Add(new RentedChannel(voiceChannel, socketUser));
            voiceChannel.AddPermissionOverwriteAsync(socketUser, DefaultPermissions);
            Write();
        }

        /// <summary>
        /// Gets a category based off of the provided name.
        /// </summary>
        /// <param name="channel">The channel.</param>
        /// <returns>The found channel, or null if one is not found.</returns>
        public static RentedChannel Get(SocketChannel channel)
        {
            foreach (RentedChannel rentedChannel in channels)
            {
                if (channel.Id == rentedChannel.ChannelId)
                    return rentedChannel;
            }

            return null;
        }

        /// <summary>
        /// Gets a category based off of the provided name.
        /// </summary>
        /// <param name="user">The owner of the channel.</param>
        /// <returns>The found channel, or null if one is not found.</returns>
        public static RentedChannel Get(SocketUser user)
        {
            foreach (RentedChannel rentedChannel in channels)
            {
                if (user.Id == rentedChannel.OwnerId)
                    return rentedChannel;
            }

            return null;
        }

        /// <summary>
        /// Deletes the category and all the channels within it.
        /// </summary>
        /// <returns>Whether the category was successfully wiped.</returns>
        public async Task<bool> DeleteAsync()
        {
            SocketGuild guild = Bot.Client.GetGuild(GuildId);
            if (guild == null)
            {
                Logger.Error("Unable to find guild!");
                return false;
            }

            SocketVoiceChannel voiceChannel = guild.GetVoiceChannel(ChannelId);
            if (voiceChannel != null)
                await voiceChannel.DeleteAsync();

            channels.Remove(this);
            Write();
            return true;
        }
    }
}