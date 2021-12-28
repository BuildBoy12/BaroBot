// -----------------------------------------------------------------------
// <copyright file="ReloadCommand.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the CC BY-SA 3.0 license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Commands
{
    using System;
    using System.Threading.Tasks;
    using BaroBot.API;
    using Discord;
    using Discord.Commands;

    /// <inheritdoc/>
    public class ReloadCommand : Command
    {
        /// <inheritdoc/>
        public override bool IsEnabled { get; set; } = true;

        /// <inheritdoc/>
        public override string Name { get; set; } = "reload";

        /// <inheritdoc/>
        public override string[] Aliases { get; set; } = { "rld" };

        /// <inheritdoc/>
        public override string Syntax { get; set; } = "{Prefix}reload";

        /// <inheritdoc/>
        public override string Description { get; set; } = "Reloads all configs and commands.";

        /// <inheritdoc/>
        public override bool IsStaff { get; set; } = true;

        /// <inheritdoc/>
        public override string Category { get; set; } = "Development";

        /// <inheritdoc/>
        public override async Task Run(ArraySegment<string> arguments, SocketCommandContext context)
        {
            Bot.Config = Config.Generate();
            ReloadCommands();
            await context.Message.ReplyAsync("Done!");
        }
    }
}