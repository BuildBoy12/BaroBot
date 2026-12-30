// -----------------------------------------------------------------------
// <copyright file="Bot.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

using BaroBot;
using BaroBot.Events;
using BaroBot.Services;
using Discord;
using Discord.Interactions;
using Discord.WebSocket;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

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

    serviceCollection.AddSingleton(client)
        .AddSingleton(new InteractionService(client, new InteractionServiceConfig { DefaultRunMode = RunMode.Async }))
        .AddSingleton<EnvironmentConfig>()
        .AddSingleton<DatabaseService>()
        .AddSingleton<SteamLinkService>()
        .AddMemoryCache()
        .AddSingleton<MessageCachingService>()
        .AddSingleton<IEventDispatcher, EventDispatcher>()
        .AddHostedService(p => p.GetRequiredService<DatabaseService>())
        .AddHostedService(p => p.GetRequiredService<MessageCachingService>())
        .AddHostedService(p => p.GetRequiredService<SteamLinkService>())
        .AddHostedService<MessageLoggingService>()
        .AddHostedService<RentGeneratorService>()
        .AddHostedService<SlashCommandService>()
        .AddHostedService<StartupService>();
}
