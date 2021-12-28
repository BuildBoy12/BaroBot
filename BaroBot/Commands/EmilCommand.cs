// -----------------------------------------------------------------------
// <copyright file="EmilCommand.cs" company="Build">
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
    public class EmilCommand : Command
    {
        /// <inheritdoc/>
        public override bool IsEnabled { get; set; } = true;

        /// <inheritdoc/>
        public override string Name { get; set; } = "emil";

        /// <inheritdoc/>
        public override string[] Aliases { get; set; }

        /// <inheritdoc/>
        public override string Syntax { get; set; } = "Emil";

        /// <inheritdoc/>
        public override string Description { get; set; } = "Emil";

        /// <inheritdoc/>
        public override bool IsStaff { get; set; } = false;

        /// <inheritdoc/>
        public override string Category { get; set; }

        /// <inheritdoc/>
        public override bool IsHidden { get; set; } = true;

        /// <inheritdoc/>
        public override async Task Run(ArraySegment<string> arguments, SocketCommandContext context)
        {
            await context.Channel.SendMessageAsync("https://external-content.duckduckgo.com/iu/?u=http%3A%2F%2Forig11.deviantart.net%2Fbe15%2Ff%2F2017%2F064%2Fc%2F4%2Fnier__automata_icon__14__by_malfacio-db1bem4.png&f=1&nofb=1");
        }
    }
}