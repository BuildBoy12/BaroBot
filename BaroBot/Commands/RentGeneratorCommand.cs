// -----------------------------------------------------------------------
// <copyright file="RentGeneratorCommand.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the CC BY-SA 3.0 license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Commands
{
    using System;
    using System.Threading.Tasks;
    using BaroBot.API;
    using BaroBot.API.Renting;
    using Discord;
    using Discord.Commands;
    using Discord.Rest;

    /// <inheritdoc/>
    public class RentGeneratorCommand : Command
    {
        /// <inheritdoc/>
        public override bool IsEnabled { get; set; } = true;

        /// <inheritdoc/>
        public override string Name { get; set; } = "makegenerator";

        /// <inheritdoc/>
        public override string[] Aliases { get; set; } = { "mrg" };

        /// <inheritdoc/>
        public override string Syntax { get; set; } = "Syntax: {Prefix}makegenerator <Channel Name>";

        /// <inheritdoc/>
        public override string Description { get; set; } = "Makes a new channel that generates rented channels with the specified name.";

        /// <inheritdoc/>
        public override bool IsStaff { get; set; } = true;

        /// <inheritdoc/>
        public override string Category { get; set; } = "Administrative";

        /// <inheritdoc/>
        public override async Task Run(ArraySegment<string> arguments, SocketCommandContext context)
        {
            if (context.Guild == null)
            {
                await context.Message.ReplyAsync("This command must be used in a guild!");
                return;
            }

            if (arguments.Count == 0)
            {
                await context.Message.ReplyAsync("A channel name is required.");
                return;
            }

            string name = string.Join(" ", arguments);
            RestVoiceChannel channel = await context.Guild.CreateVoiceChannelAsync(name);
            RentGenerator.Add(channel);
            await context.Message.ReplyAsync("Created.");
        }
    }
}