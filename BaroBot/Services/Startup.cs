// -----------------------------------------------------------------------
// <copyright file="Startup.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the CC BY-SA 3.0 license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Services
{
    using System.Threading.Tasks;
    using BaroBot.API;
    using BaroBot.API.Renting;
    using Discord;
    using Discord.WebSocket;

    /// <summary>
    /// Handles the startup of the bot.
    /// </summary>
    public class Startup
    {
        private readonly DiscordSocketClient discord;
        private readonly Config config;

        /// <summary>
        /// Initializes a new instance of the <see cref="Startup"/> class.
        /// </summary>
        /// <param name="discord">An instance of the <see cref="DiscordSocketClient"/> class.</param>
        /// <param name="config">An instance of the <see cref="Config"/> class.</param>
        public Startup(DiscordSocketClient discord, Config config)
        {
            this.discord = discord;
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
                Logger.Error("Please provide your Discord token in config.yml.");
                return;
            }

            discord.Ready += OnReady;

            await discord.LoginAsync(TokenType.Bot, token);
            await discord.StartAsync();
        }

        private static Task OnReady()
        {
            Command.ReloadCommands();

            Category.Read();
            RentedChannel.Read();
            RentGenerator.Read();

            Logger.Info("Connection established.");
            return Task.CompletedTask;
        }
    }
}