// -----------------------------------------------------------------------
// <copyright file="Startup.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Services;

using System;
using System.Threading.Tasks;
using BaroBot.API;
using BaroBot.API.Renting;
using Discord;
using Discord.Interactions;
using Discord.WebSocket;

/// <summary>
/// Handles the startup of the bot.
/// </summary>
public class Startup
{
    private readonly DiscordSocketClient discord;
    private readonly InteractionService interactionService;
    private readonly Config config;

    /// <summary>
    /// Initializes a new instance of the <see cref="Startup"/> class.
    /// </summary>
    /// <param name="discord">An instance of the <see cref="DiscordSocketClient"/> class.</param>
    /// <param name="interactionService">An instance of the <see cref="InteractionService"/> class.</param>
    /// <param name="config">An instance of the <see cref="Config"/> class.</param>
    public Startup(DiscordSocketClient discord, InteractionService interactionService, Config config)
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
        Command.ReloadCommands();

        Category.Read();
        RentedChannel.Read();
        RentGenerator.Read();

        try
        {
            await interactionService.RegisterCommandsToGuildAsync(560222296724471830);
        }
        catch (Exception e)
        {
            Log.Error($"Error while registering guild commands: {e}");
        }

        Log.Info("Connection established.");
    }
}