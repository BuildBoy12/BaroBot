// -----------------------------------------------------------------------
// <copyright file="Bot.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

using BaroBot.API;
using BaroBot.Configuration;
using BaroBot.Database;
using BaroBot.Services;
using Discord;
using Discord.Interactions;
using Discord.WebSocket;
using Microsoft.Extensions.DependencyInjection;

ServiceCollection services = new ServiceCollection();
if (!ConfigureServices(services))
    return;

ServiceProvider provider = services.BuildServiceProvider();
provider.GetRequiredService<MessageLoggingService>();
provider.GetRequiredService<RentGeneratorService>();
await provider.GetRequiredService<SlashCommandService>().InstallCommandsAsync();
await provider.GetRequiredService<StartupService>().StartAsync();

await Task.Delay(-1);

bool ConfigureServices(ServiceCollection serviceCollection)
{
    DiscordSocketClient client = new DiscordSocketClient(new DiscordSocketConfig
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
            .AddSingleton(ConfigReader.Read())
            .AddSingleton<Database>()
            .AddSingleton<MessageLoggingService>()
            .AddSingleton<RentGeneratorService>()
            .AddSingleton<SlashCommandService>()
            .AddSingleton<StartupService>();
    }
    catch (Exception e)
    {
        Log.Error($"An error occured while initiating services!\n{e}");
        return false;
    }

    return true;
}