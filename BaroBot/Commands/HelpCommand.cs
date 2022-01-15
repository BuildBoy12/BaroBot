// -----------------------------------------------------------------------
// <copyright file="HelpCommand.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the CC BY-SA 3.0 license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Commands
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using System.Threading.Tasks;
    using BaroBot.API;
    using Discord;
    using Discord.Commands;
    using Discord.WebSocket;

    /// <inheritdoc />
    public class HelpCommand : Command
    {
        /// <inheritdoc />
        public override bool IsEnabled { get; set; } = true;

        /// <inheritdoc />
        public override string Name { get; set; } = "help";

        /// <inheritdoc/>
        public override string[] Aliases { get; set; } = Array.Empty<string>();

        /// <inheritdoc />
        public override string Syntax { get; set; } = "Syntax: {Prefix}help <command>";

        /// <inheritdoc />
        public override string Description { get; set; } = "It's the help about the help to help you.";

        /// <inheritdoc />
        public override bool IsStaff { get; set; } = false;

        /// <inheritdoc />
        public override string Category { get; set; } = "Base";

        /// <inheritdoc />
        public override async Task Run(ArraySegment<string> arguments, SocketCommandContext context)
        {
            if (arguments.Count == 0)
            {
                await SendBaseHelpMsg(context);
                return;
            }

            Command command = Get(arguments.At(0));
            if (command == null || (command.IsStaff && !context.User.IsStaff()))
            {
                await SendBaseHelpMsg(context);
                return;
            }

            await context.Message.ReplyAsync(embed: new EmbedBuilder()
                .WithTitle(command.Name.FirstCharToUpper())
                .WithDescription(command.Syntax.CodeLine().Replace("{Prefix}", Bot.Config.Prefix) + Environment.NewLine + command.Description)
                .WithFooter(Bot.Config.Translations.CommandListFooter.Replace("{Prefix}", Bot.Config.Prefix))
                .WithColor(Color.Red).Build());
        }

        private static async Task SendBaseHelpMsg(SocketCommandContext ctx)
        {
            StringBuilder commandList = new StringBuilder();

            List<Command> withoutCategory = new List<Command>();
            foreach ((string category, List<Command> commands) in AvailableCommands)
            {
                if (string.IsNullOrEmpty(category))
                {
                    withoutCategory.AddRange(commands);
                    continue;
                }

                if (commands.All(command => command.IsHidden || (command.IsStaff && !ctx.User.IsStaff())))
                    continue;

                commandList.AppendLine().AppendLine().Append(category.Bold().Underline());
                AppendCommands(ref commandList, commands, ctx.User);
            }

            if (withoutCategory.Count > 0 && !withoutCategory.All(command => command.IsHidden || (command.IsStaff && !ctx.User.IsStaff())))
            {
                commandList.AppendLine().AppendLine().Append(Bot.Config.Translations.Uncategorized.Bold().Underline());
                AppendCommands(ref commandList, withoutCategory, ctx.User);
            }

            await ctx.Message.ReplyAsync(embed: new EmbedBuilder()
                .WithTitle("Available Commands")
                .WithDescription(commandList.ToString())
                .WithFooter(Bot.Config.Translations.CommandListFooter.Replace("{Prefix}", Bot.Config.Prefix))
                .WithColor(Color.DarkRed).Build());
        }

        private static void AppendCommands(ref StringBuilder stringBuilder, IEnumerable<Command> commands, SocketUser socketUser)
        {
            foreach (Command command in commands)
            {
                if (command.IsHidden || (command.IsStaff && !socketUser.IsStaff()))
                    continue;

                stringBuilder.AppendLine().Append(command.Name.Bold()).Append(" ").Append(command.Description);
            }
        }
    }
}