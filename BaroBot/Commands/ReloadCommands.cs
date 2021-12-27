// -----------------------------------------------------------------------
// <copyright file="ReloadCommands.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the CC BY-SA 3.0 license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Commands
{
    using System;
    using System.Threading.Tasks;
    using BaroBot.API;
    using Discord.Commands;

    /// <inheritdoc/>
    public class ReloadCommands : Command
    {
        /// <inheritdoc/>
        public override bool IsEnabled { get; set; } = true;

        /// <inheritdoc/>
        public override string Name { get; set; } = "reloadcommands";

        /// <inheritdoc/>
        public override string[] Aliases { get; set; } = { "rldcmds" };

        /// <inheritdoc/>
        public override string Syntax { get; set; } = "{Prefix}reloadcommands";

        /// <inheritdoc/>
        public override string Description { get; set; } = "Reloads all commands.";

        /// <inheritdoc/>
        public override bool IsStaff { get; set; } = true;

        /// <inheritdoc/>
        public override string Category { get; set; } = "Development";

        /// <inheritdoc/>
        public override Task Run(ArraySegment<string> arguments, SocketCommandContext context)
        {
            ReloadCommands();
            return Task.CompletedTask;
        }
    }
}