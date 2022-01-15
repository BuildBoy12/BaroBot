// -----------------------------------------------------------------------
// <copyright file="RentGenerator.cs" company="Build">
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
    using Discord.Rest;
    using Discord.WebSocket;
    using Newtonsoft.Json;

    /// <summary>
    /// Represents a voice channel used to create rented channels.
    /// </summary>
    [Serializable]
    public class RentGenerator
    {
        private const string FileName = "RentGenerators.json";
        private static List<RentGenerator> channels;

        /// <summary>
        /// Initializes a new instance of the <see cref="RentGenerator"/> class.
        /// </summary>
        public RentGenerator()
        {
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="RentGenerator"/> class.
        /// </summary>
        /// <param name="channel">The channel to be used as the generator.</param>
        private RentGenerator(RestVoiceChannel channel)
        {
            ChannelId = channel.Id;
            GuildId = channel.GuildId;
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
        /// Reads all categories from file.
        /// </summary>
        public static void Read()
        {
            if (!File.Exists(FileName))
                File.Create(FileName).Close();

            channels = JsonConvert.DeserializeObject<List<RentGenerator>>(File.ReadAllText(FileName)) ?? new List<RentGenerator>();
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
        /// Adds a new persistant category to track.
        /// </summary>
        /// <param name="voiceChannel">The channel to save.</param>
        public static void Add(RestVoiceChannel voiceChannel)
        {
            channels.Add(new RentGenerator(voiceChannel));
            Write();
        }

        /// <summary>
        /// Gets a category based off of the provided name.
        /// </summary>
        /// <param name="channel">The channel.</param>
        /// <returns>The found category, or null if one is not found.</returns>
        public static RentGenerator Get(SocketChannel channel)
        {
            foreach (RentGenerator rentedChannel in channels)
            {
                if (channel.Id == rentedChannel.ChannelId)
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