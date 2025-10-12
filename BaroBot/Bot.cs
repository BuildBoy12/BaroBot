// -----------------------------------------------------------------------
// <copyright file="Bot.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

using BaroBot;
using BaroBot.API;
using BaroBot.Database;
using BaroBot.Events;
using BaroBot.Services;
using Discord;
using Discord.Interactions;
using Discord.WebSocket;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

await Task.Delay(5000);

await Host.CreateDefaultBuilder(args)
    .ConfigureServices((_, services) =>
        ConfigureServices(services))
    .Build()
    .RunAsync();

return;

void ConfigureServices(IServiceCollection serviceCollection)
{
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
            .AddSingleton<EnvironmentConfig>()
            .AddSingleton<Database>()
            .AddSingleton<IEventDispatcher, EventDispatcher>()
            .AddHostedService<MessageLoggingService>()
            .AddHostedService<RentGeneratorService>()
            .AddHostedService<SlashCommandService>()
            .AddHostedService<StartupService>();
    }
    catch (Exception e)
    {
        Log.Error($"An error occured while initiating services!\n{e}");
    }
}