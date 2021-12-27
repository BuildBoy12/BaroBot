// -----------------------------------------------------------------------
// <copyright file="CommandHandler.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the CC BY-SA 3.0 license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Services
{
    using System;
    using System.Threading.Tasks;
    using BaroBot.API;
    using Discord;
    using Discord.Commands;
    using Discord.WebSocket;

    /// <summary>
    /// Handles all commands executed by the end users.
    /// </summary>
    public class CommandHandler
    {
        private readonly Config config;
        private readonly DiscordSocketClient discord;

        /// <summary>
        /// Initializes a new instance of the <see cref="CommandHandler"/> class.
        /// </summary>
        /// <param name="discord">An instance of the <see cref="DiscordSocketClient"/> class.</param>
        /// <param name="config">An instance of the <see cref="Config"/> class.</param>
        public CommandHandler(DiscordSocketClient discord, Config config)
        {
            this.discord = discord;
            this.config = config;
            discord.MessageReceived += OnMessageReceived;
        }

        private async Task OnMessageReceived(SocketMessage socketMessage)
        {
            if (socketMessage.Author.IsBot || !(socketMessage is SocketUserMessage msg))
                return;

            if (!msg.Content.StartsWith(config.Prefix))
               return;

            string sentCommand = msg.Content.Substring(config.Prefix.Length);
            if (string.IsNullOrEmpty(sentCommand))
                return;

            string[] arguments = sentCommand.Split(' ');
            string parsedCommand = arguments[0];
            Command command = Command.Get(parsedCommand);
            if (command == null)
                return;

            SocketCommandContext context = new SocketCommandContext(discord, msg);

            try
            {
                await command.Run(arguments.Segment(1), context);
            }
            catch (Exception e)
            {
                Logger.Error(e);
                await context.Message.ReplyAsync(config.Translations.CommandError);
            }
        }
    }
}