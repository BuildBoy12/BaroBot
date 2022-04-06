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
        public ulong GuildId { get; set; }

        public ulong ChannelId { get; set; }
    }
}