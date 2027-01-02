// -----------------------------------------------------------------------
// <copyright file="Bot.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

using BaroBot;
using BaroBot.Database.UserTypes;
using BaroBot.Events;
using BaroBot.GameServerControl;
using BaroBot.Services;
using Discord;
using Discord.Interactions;
using Discord.WebSocket;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

var host = Host.CreateDefaultBuilder(args)
    .ConfigureLogging(logging => logging.ClearProviders().AddJsonConsole())
    .ConfigureServices((_, services) =>
        ConfigureServices(services))
    .Build();

// NHibernate constructs custom user types directly.
IntListJsonType.Logger = host.Services.GetRequiredService<ILogger<IntListJsonType>>();
await host.RunAsync();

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
        .AddSingleton<GuildPolicy>()
        .AddSingleton<GameFleet>()
        .AddSingleton<CommandCatalog>()
        .AddSingleton<DatabaseService>()
        .AddSingleton<SteamLinkService>()
        .AddMemoryCache()
        .AddSingleton<MessageCachingService>()
        .AddSingleton<IEventDispatcher, EventDispatcher>()
        .AddHostedService<DiscordLoggingService>()
        .AddHostedService(p => p.GetRequiredService<DatabaseService>())
        .AddHostedService(p => p.GetRequiredService<MessageCachingService>())
        .AddHostedService(p => p.GetRequiredService<SteamLinkService>())
        .AddHostedService<GuildRetentionService>()
        .AddHostedService<MessageLoggingService>()
        .AddHostedService<RentGeneratorService>()
        .AddHostedService<SlashCommandService>()
        .AddHostedService<StartupService>();
}
