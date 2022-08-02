// -----------------------------------------------------------------------
// <copyright file="Bot.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot;

using System;
using System.Threading.Tasks;
using BaroBot.Services;
using Discord;
using Discord.Interactions;
using Discord.WebSocket;
using Microsoft.Extensions.DependencyInjection;

/// <summary>
/// The main initialization class.
/// </summary>
public class Bot
{
    static Bot()
    {
        Config = Config.Generate();
    }

    /// <summary>
    /// Gets a static instance of the <see cref="BaroBot.Config"/> class.
    /// </summary>
    public static Config Config { get; internal set; }

    /// <summary>
    /// Gets the only existing client instance.
    /// </summary>
    public static DiscordSocketClient Client { get; private set; }

    /// <summary>
    /// Gets a global instance of the <see cref="Random"/> class.
    /// </summary>
    public static Random Random { get; } = new();

    /// <summary>
    /// Entry point for initialization of all bot modules and services.
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation.</returns>
    public static async Task StartAsync()
    {
        await RunAsync();
    }

    private static async Task RunAsync()
    {
        Log.Info("Initializing bot.");

        ServiceCollection services = new ServiceCollection();
        ConfigureServices(services);

        ServiceProvider provider = services.BuildServiceProvider();

        await provider.GetRequiredService<SlashCommandService>().InstallCommandsAsync();

        provider.GetRequiredService<CommandHandler>();
        provider.GetRequiredService<MessageLogging>();
        provider.GetRequiredService<RentHandler>();

        await provider.GetRequiredService<Startup>().StartAsync();
        await Task.Delay(-1);
    }

    private static void ConfigureServices(IServiceCollection services)
    {
        Client = new DiscordSocketClient(new DiscordSocketConfig
        {
            LogLevel = LogSeverity.Verbose,
            MessageCacheSize = 1000,
            GatewayIntents = GatewayIntents.All,
        });

        InteractionService interactionService = new InteractionService(Client);
        services.AddSingleton(Client)
            .AddSingleton(interactionService)
            .AddSingleton(Config)
            .AddSingleton<Startup>()
            .AddSingleton<SlashCommandService>()
            .AddSingleton<CommandHandler>()
            .AddSingleton<MessageLogging>()
            .AddSingleton<RentHandler>();
    }
}