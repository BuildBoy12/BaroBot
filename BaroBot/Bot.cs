// -----------------------------------------------------------------------
// <copyright file="Bot.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the CC BY-SA 3.0 license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot
{
    using System.Threading.Tasks;
    using BaroBot.API;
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
        public static Config Config { get; private set; }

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
            ConfigureCommands();
            Category.Read();

            var provider = services.BuildServiceProvider();
            provider.GetRequiredService<CommandHandler>();

            await provider.GetRequiredService<Startup>().StartAsync();
            await Task.Delay(-1);
        }

        private void ConfigureServices(IServiceCollection services)
        {
            services.AddSingleton(new DiscordSocketClient(new DiscordSocketConfig
                {
                    LogLevel = LogSeverity.Verbose,
                    MessageCacheSize = 1000,
                    GatewayIntents = GatewayIntents.All,
                })).AddSingleton<CommandHandler>()
                .AddSingleton<Startup>()
                .AddSingleton(Config);
        }

        private void ConfigureCommands()
        {
            Config.Commands.GenerateCategoryCommand.TryRegister();
            Config.Commands.HelpCommand.TryRegister();
            Config.Commands.PingCommand.TryRegister();
            Config.Commands.ReloadCommands.TryRegister();
            Config.Commands.RemoveCategoryCommand.TryRegister();
            Config.Commands.RoleCommand.TryRegister();

            Command.ReloadCommands();
        }
    }
}