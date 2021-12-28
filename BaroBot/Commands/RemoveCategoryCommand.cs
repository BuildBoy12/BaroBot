// -----------------------------------------------------------------------
// <copyright file="RemoveCategoryCommand.cs" company="Build">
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
    using Discord.WebSocket;

    /// <inheritdoc/>
    public class RemoveCategoryCommand : Command
    {
        /// <inheritdoc/>
        public override bool IsEnabled { get; set; } = true;

        /// <inheritdoc/>
        public override string Name { get; set; } = "removecategory";

        /// <inheritdoc/>
        public override string[] Aliases { get; set; } = { "rc" };

        /// <inheritdoc/>
        public override string Syntax { get; set; } = "Syntax: {Prefix}removecategory";

        /// <inheritdoc/>
        public override string Description { get; set; } = "Deletes the specified category.";

        /// <inheritdoc/>
        public override bool IsStaff { get; set; } = true;

        /// <inheritdoc/>
        public override string Category { get; set; } = "Administrative";

        /// <inheritdoc/>
        public override async Task Run(ArraySegment<string> arguments, SocketCommandContext context)
        {
            SocketGuild guild = context.Guild;
            if (guild == null)
            {
                await context.Message.ReplyAsync("You must use this command in a server!");
                return;
            }

            if (arguments.Count == 0)
            {
                await context.Message.ReplyAsync("Specify the name of the category.");
                return;
            }

            string name = string.Join(' ', arguments);
            Category category = API.Category.Get(name);
            if (category == null)
            {
                await context.Message.ReplyAsync("Unable to find a category with that name!");
                return;
            }

            if (!await category.DeleteAsync())
            {
                await context.Message.ReplyAsync("An error occured while deleting the category!");
                return;
            }

            await context.Message.ReplyAsync("Done!");
        }
    }
}