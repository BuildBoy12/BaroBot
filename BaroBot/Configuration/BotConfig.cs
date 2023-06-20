// -----------------------------------------------------------------------
// <copyright file="BotConfig.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Configuration;

/// <summary>
/// Represents the configuration for the creation of the discord bot.
/// </summary>
public class BotConfig
{
    /// <summary>
    /// Gets or sets the discord token to login with.
    /// </summary>
    public string DiscordToken { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the path to the local database file.
    /// </summary>
    public string DatabaseFile { get; set; } = "BaroBot.db";

    /// <summary>
    /// Gets or sets the password for the mysql database.
    /// </summary>
    public string DatabasePassword { get; set; } = "supersecretpassword";
}