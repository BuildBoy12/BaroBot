// -----------------------------------------------------------------------
// <copyright file="EnvironmentConfig.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot;

/// <summary>
/// Stores environment variables declared in the DockerFile as persistant properties.
/// </summary>
public class EnvironmentConfig
{
    /// <summary>
    /// Gets the discord token to start the bot.
    /// </summary>
    public string? DiscordToken { get; } = Environment.GetEnvironmentVariable("BAROBOT_DISCORD_TOKEN");

    /// <summary>
    /// Gets the MySQL database IP.
    /// </summary>
    public string? DatabaseIp { get; } = Environment.GetEnvironmentVariable("BAROBOT_DATABASE_IP");

    /// <summary>
    /// Gets the MySQL database port.
    /// </summary>
    public string? DatabasePort { get; } = Environment.GetEnvironmentVariable("BAROBOT_DATABASE_PORT");

    /// <summary>
    /// Gets the MySQL database name.
    /// </summary>
    public string? DatabaseName { get; } = Environment.GetEnvironmentVariable("BAROBOT_DATABASE_NAME");

    /// <summary>
    /// Gets the MySQL database password.
    /// </summary>
    public string? DatabasePassword { get; } = Environment.GetEnvironmentVariable("BAROBOT_DATABASE_PASSWORD");

    /// <summary>
    /// Gets the MySQL database user.
    /// </summary>
    public string? DatabaseUser { get; } = Environment.GetEnvironmentVariable("BAROBOT_DATABASE_USER");

    /// <summary>
    /// Gets the Steam API key.
    /// </summary>
    public string? SteamApiKey { get; } = Environment.GetEnvironmentVariable("BAROBOT_STEAM_API_KEY");
}