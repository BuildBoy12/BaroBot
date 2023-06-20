// -----------------------------------------------------------------------
// <copyright file="StartupService.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Services;

using BaroBot.API;
using BaroBot.Configuration;
using Discord;
using Discord.WebSocket;

/// <summary>
/// Handles the startup of the bot.
/// </summary>
public class StartupService
{
    private readonly DiscordSocketClient discord;
    private readonly BotConfig config;

    /// <summary>
    /// Initializes a new instance of the <see cref="StartupService"/> class.
    /// </summary>
    /// <param name="discord">An instance of the <see cref="DiscordSocketClient"/> class.</param>
    /// <param name="config">An instance of the <see cref="BotConfig"/> class.</param>
    public StartupService(DiscordSocketClient discord, BotConfig config)
    {
        this.discord = discord;
        this.config = config;
    }

    /// <summary>
    /// Handles the starting and login of the bot.
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation.</returns>
    public async Task StartAsync()
    {
        string token = config.DiscordToken;
        if (string.IsNullOrEmpty(token))
        {
            Log.Error("Please provide your Discord token in config.json.");
            return;
        }

        discord.Ready += OnReady;

        await discord.LoginAsync(TokenType.Bot, token);
        await discord.StartAsync();
    }

    private Task OnReady()
    {
        Log.Info($"Logged in as {discord.CurrentUser.Username}");
        return Task.CompletedTask;
    }
}