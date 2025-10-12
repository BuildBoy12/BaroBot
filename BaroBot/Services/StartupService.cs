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
using Microsoft.Extensions.Hosting;

/// <summary>
/// Handles the startup of the bot.
/// </summary>
public class StartupService : IHostedService
{
    private readonly DiscordSocketClient _discord;
    private readonly EnvironmentConfig _environmentConfig;

    /// <summary>
    /// Initializes a new instance of the <see cref="StartupService"/> class.
    /// </summary>
    /// <param name="discord">An instance of the <see cref="DiscordSocketClient"/> class.</param>
    /// <param name="environmentConfig">An instance of the <see cref="EnvironmentConfig"/>.</param>
    public StartupService(DiscordSocketClient discord, EnvironmentConfig environmentConfig)
    {
        _discord = discord;
        _environmentConfig = environmentConfig;
    }

    /// <inheritdoc />
    public Task StartAsync(CancellationToken cancellationToken)
    {
        Task.Run(StartBotAsync, cancellationToken);
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public async Task StopAsync(CancellationToken cancellationToken)
    {
        await _discord.StopAsync();
        Log.Info("Stopped Bot Service");
    }

    private async Task StartBotAsync()
    {
        if (string.IsNullOrEmpty(_environmentConfig.DiscordToken))
        {
            Log.Error("Please provide your Discord token using the env variable BAROBOT_DISCORD_TOKEN");
            return;
        }

        try
        {
            TokenUtils.ValidateToken(TokenType.Bot, _environmentConfig.DiscordToken);
        }
        catch (Exception e)
        {
            Log.Error($"An exception has occured while validating the discord bot token:\n{e}");
            return;
        }

        _discord.Ready += OnReady;

        Log.Info("Starting bot...");
        await _discord.LoginAsync(TokenType.Bot, _environmentConfig.DiscordToken);
        await _discord.StartAsync();

        foreach (var guild in _discord.Guilds)
            await guild.DownloadUsersAsync();
    }

    private Task OnReady()
    {
        Log.Info($"Logged in as {_discord.CurrentUser.Username}");
        return Task.CompletedTask;
    }
}