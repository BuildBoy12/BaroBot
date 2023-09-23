// -----------------------------------------------------------------------
// <copyright file="StartupService.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Services;

using BaroBot.API;
using Discord;
using Discord.WebSocket;

/// <summary>
/// Handles the startup of the bot.
/// </summary>
public class StartupService
{
    private readonly DiscordSocketClient _discord;

    /// <summary>
    /// Initializes a new instance of the <see cref="StartupService"/> class.
    /// </summary>
    /// <param name="discord">An instance of the <see cref="DiscordSocketClient"/> class.</param>
    public StartupService(DiscordSocketClient discord)
    {
        _discord = discord;
    }

    /// <summary>
    /// Starts the bot asynchronously.
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation.</returns>
    public async Task StartAsync()
    {
        string? token = Environment.GetEnvironmentVariable("BAROBOT_DISCORD_TOKEN");
        if (string.IsNullOrEmpty(token))
        {
            Log.Error("Please provide your Discord token using the env variable BAROBOT_DISCORD_TOKEN");
            return;
        }

        try
        {
            TokenUtils.ValidateToken(TokenType.Bot, token);
        }
        catch (Exception e)
        {
            Log.Error($"An exception has occured while validating the discord bot token:\n{e}");
            return;
        }

        _discord.Ready += OnReady;

        await _discord.LoginAsync(TokenType.Bot, token);
        await _discord.StartAsync();
        Log.Info("Starting bot...");
    }

    private Task OnReady()
    {
        Log.Info($"Logged in as {_discord.CurrentUser.Username}");
        return Task.CompletedTask;
    }
}