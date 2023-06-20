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
    private readonly DiscordSocketClient discord;

    /// <summary>
    /// Initializes a new instance of the <see cref="StartupService"/> class.
    /// </summary>
    /// <param name="discord">An instance of the <see cref="DiscordSocketClient"/> class.</param>
    public StartupService(DiscordSocketClient discord)
    {
        this.discord = discord;
    }

    /// <summary>
    /// Handles the starting and login of the bot.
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
            Log.Error($"An exception has occured when logging into discord:\n{e}");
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