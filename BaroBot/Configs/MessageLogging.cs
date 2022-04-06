// -----------------------------------------------------------------------
// <copyright file="MessageLogging.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the CC BY-SA 3.0 license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Configs
{
    /// <summary>
    /// Handles configs related to message logging.
    /// </summary>
    public class MessageLogging
    {
        /// <summary>
        /// Gets or sets the id of the guild to log.
        /// </summary>
        public ulong GuildId { get; set; }

        /// <summary>
        /// Gets or sets the id of the channel to log in.
        /// </summary>
        public ulong ChannelId { get; set; }
    }
}