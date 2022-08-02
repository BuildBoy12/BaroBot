// -----------------------------------------------------------------------
// <copyright file="StartupService.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Services;

using BaroBot.API;
using Discord;
using Discord.Interactions;
using Discord.WebSocket;

/// <summary>
/// Handles the startup of the bot.
/// </summary>
public class StartupService
{
    private readonly DiscordSocketClient discord;
    private readonly InteractionService interactionService;
    private readonly Config config;

    /// <summary>
    /// Initializes a new instance of the <see cref="StartupService"/> class.
    /// </summary>
    /// <param name="discord">An instance of the <see cref="DiscordSocketClient"/> class.</param>
    /// <param name="interactionService">An instance of the <see cref="InteractionService"/> class.</param>
    /// <param name="config">An instance of the <see cref="Config"/> class.</param>
    public StartupService(DiscordSocketClient discord, InteractionService interactionService, Config config)
    {
        this.discord = discord;
        this.interactionService = interactionService;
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
            Log.Error("Please provide your Discord token in config.yml.");
            return;
        }

        discord.Ready += OnReady;

        await discord.LoginAsync(TokenType.Bot, token);
        await discord.StartAsync();
    }

    private async Task OnReady()
    {
        try
        {
            // await interactionService.RegisterCommandsGloballyAsync();
            Log.Info($"Logged in as {discord.CurrentUser.Username}");

            // Baro Server
            // await interactionService.RegisterCommandsToGuildAsync(560222296724471830);

            // Test Server
            await interactionService.RegisterCommandsToGuildAsync(709385118476927007);
        }
        catch (Exception e)
        {
            Log.Error($"[{nameof(OnReady)}] {e}");
        }
    }
}