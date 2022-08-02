// -----------------------------------------------------------------------
// <copyright file="MessageLoggingConfig.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Configs;

/// <summary>
/// Handles configs related to message logging.
/// </summary>
public class MessageLoggingConfig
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