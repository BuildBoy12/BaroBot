// -----------------------------------------------------------------------
// <copyright file="PingCommand.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the CC BY-SA 3.0 license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Commands
{
    using System;
    using System.Threading.Tasks;
    using BaroBot.API;
    using BaroBot.Services;
    using Discord.Commands;

    /// <inheritdoc />
    public class PingCommand : Command
    {
        /// <inheritdoc />
        public override bool IsEnabled { get; set; } = true;

        /// <inheritdoc />
        public override string Name { get; set; } = "ping";

        /// <inheritdoc/>
        public override string[] Aliases { get; set; } = Array.Empty<string>();

        /// <inheritdoc/>
        public override string Syntax { get; set; } = "{Prefix}ping";

        /// <inheritdoc />
        public override string Description { get; set; } = "Replies with the bots current latency.";

        /// <inheritdoc/>
        public override bool IsStaff { get; set; } = false;

        /// <inheritdoc />
        public override string Category { get; set; } = "Base";

        /// <summary>
        /// Gets or sets the response to the 'ping' command.
        /// </summary>
        public string Response { get; set; } = "Pong! {Latency}ms";

        /// <inheritdoc/>
        public override async Task Run(ArraySegment<string> arguments, SocketCommandContext context)
        {
            await context.Channel.SendMessageAsync(Response.Replace("{Latency}", Startup.Client.Latency.ToString()));
        }
    }
}