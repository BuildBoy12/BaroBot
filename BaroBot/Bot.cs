// -----------------------------------------------------------------------
// <copyright file="Bot.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

using BaroBot;
using BaroBot.Database;
using BaroBot.Services;
using Discord;
using Discord.Interactions;
using Discord.WebSocket;
using Microsoft.Extensions.DependencyInjection;

ServiceCollection services = new ServiceCollection();
ConfigureServices(services);

ServiceProvider provider = services.BuildServiceProvider();
provider.GetRequiredService<MessageLoggingService>();
provider.GetRequiredService<RentGeneratorService>();
await provider.GetRequiredService<SlashCommandService>().InstallCommandsAsync();
await provider.GetRequiredService<StartupService>().StartAsync();

await Task.Delay(-1);

void ConfigureServices(ServiceCollection serviceCollection)
{
    DiscordSocketClient client = new DiscordSocketClient(new DiscordSocketConfig
    {
        LogLevel = LogSeverity.Verbose,
        MessageCacheSize = 1000,
        GatewayIntents = GatewayIntents.AllUnprivileged | GatewayIntents.GuildMembers,
    });

    serviceCollection.AddSingleton(client)
        .AddSingleton(new InteractionService(client))
        .AddSingleton(Config.Generate())
        .AddSingleton<Database>()
        .AddSingleton<MessageLoggingService>()
        .AddSingleton<RentGeneratorService>()
        .AddSingleton<SlashCommandService>()
        .AddSingleton<StartupService>();
}