// -----------------------------------------------------------------------
// <copyright file="Bot.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

using BaroBot.API;
using BaroBot.Database;
using BaroBot.Services;
using Discord;
using Discord.Interactions;
using Discord.WebSocket;
using Lavalink4NET.Extensions;
using Microsoft.Extensions.DependencyInjection;

ServiceCollection services = new();
if (!ConfigureServices(services))
    return;

ServiceProvider provider = services.BuildServiceProvider();
provider.GetRequiredService<MessageLoggingService>();
provider.GetRequiredService<RentGeneratorService>();
await provider.GetRequiredService<SlashCommandService>().StartAsync();
await provider.GetRequiredService<StartupService>().StartAsync();

await Task.Delay(-1);

bool ConfigureServices(ServiceCollection serviceCollection)
{
    Log.Info("Configuring services");
    DiscordSocketClient client = new(new DiscordSocketConfig
    {
        LogLevel = LogSeverity.Verbose,
        MessageCacheSize = 1000,
        GatewayIntents = GatewayIntents.AllUnprivileged |
                         GatewayIntents.GuildMembers |
                         GatewayIntents.MessageContent,
    });

    try
    {
        serviceCollection.AddSingleton(client)
            .AddSingleton(new InteractionService(client))
            .AddSingleton<Database>()
            .AddSingleton<MessageLoggingService>()
            .AddSingleton<RentGeneratorService>()
            .AddSingleton<SlashCommandService>()
            .AddSingleton<StartupService>();

        services.AddLavalink();
    }
    catch (Exception e)
    {
        Log.Error($"An error occured while initiating services!\n{e}");
        return false;
    }

    Log.Info("Services configured!");
    return true;
}