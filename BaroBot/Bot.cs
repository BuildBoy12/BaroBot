// -----------------------------------------------------------------------
// <copyright file="Bot.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the CC BY-SA 3.0 license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot
{
    using System;
    using System.Threading.Tasks;
    using BaroBot.Services;
    using Discord;
    using Discord.WebSocket;
    using Microsoft.Extensions.DependencyInjection;

    /// <summary>
    /// The main initialization class.
    /// </summary>
    public class Bot
    {
        private Bot(string[] args)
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
        public static Random Random { get; } = new Random();

        /// <summary>
        /// Entry point for initialization of all bot modules and services.
        /// </summary>
        /// <param name="args">The startup arguments.</param>
        /// <returns>A <see cref="Task"/> representing the asynchronous operation.</returns>
        public static async Task StartAsync(string[] args)
        {
            var bot = new Bot(args);
            await bot.RunAsync();
        }

        private async Task RunAsync()
        {
            Logger.Info("Initializing bot.");

            var services = new ServiceCollection();
            ConfigureServices(services);

            var provider = services.BuildServiceProvider();
            provider.GetRequiredService<CommandHandler>();
            provider.GetRequiredService<MessageLogging>();
            provider.GetRequiredService<RentHandler>();

            await provider.GetRequiredService<Startup>().StartAsync();
            await Task.Delay(-1);
        }

        private void ConfigureServices(IServiceCollection services)
        {
            Client = new DiscordSocketClient(new DiscordSocketConfig
            {
                LogLevel = LogSeverity.Verbose,
                MessageCacheSize = 1000,
                GatewayIntents = GatewayIntents.All,
            });

            services.AddSingleton(Client)
                .AddSingleton<Startup>()
                .AddSingleton<CommandHandler>()
                .AddSingleton<MessageLogging>()
                .AddSingleton<RentHandler>()
                .AddSingleton(Config);
        }
    }
}