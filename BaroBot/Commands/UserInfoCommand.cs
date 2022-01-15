// -----------------------------------------------------------------------
// <copyright file="UserInfoCommand.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the CC BY-SA 3.0 license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Commands
{
    using System;
    using System.Linq;
    using System.Threading.Tasks;
    using BaroBot.API;
    using Discord;
    using Discord.Commands;
    using Discord.WebSocket;

    /// <inheritdoc/>
    public class UserInfoCommand : Command
    {
        /// <inheritdoc/>
        public override bool IsEnabled { get; set; } = true;

        /// <inheritdoc/>
        public override string Name { get; set; } = "userinfo";

        /// <inheritdoc/>
        public override string[] Aliases { get; set; } = { "user" };

        /// <inheritdoc/>
        public override string Syntax { get; set; } = "Syntax: {Prefix}userinfo";

        /// <inheritdoc/>
        public override string Description { get; set; } = "Displays various info about a user.";

        /// <inheritdoc/>
        public override bool IsStaff { get; set; } = false;

        /// <inheritdoc/>
        public override string Category { get; set; } = "Base";

        /// <inheritdoc/>
        public override async Task Run(ArraySegment<string> arguments, SocketCommandContext context)
        {
            SocketUser socketUser = GetSpecifiedUser(arguments, context);
            if (socketUser is null)
            {
                await context.Message.ReplyAsync("Unable to find the specified user.");
                return;
            }

            await context.Message.ReplyAsync(embed: new EmbedBuilder()
                .WithTitle(socketUser.Username)
                .WithThumbnailUrl(socketUser.GetAvatarUrl())
                .Build());
        }

        private SocketUser GetSpecifiedUser(ArraySegment<string> arguments, SocketCommandContext context)
        {
            if (arguments.Count == 0)
                return context.User;

            if (context.Message.MentionedUsers.Count > 0)
                return context.Message.MentionedUsers.ElementAt(0);

            string specifiedUser = arguments.At(0);
            if (ulong.TryParse(specifiedUser, out ulong userId))
                return Bot.Client.GetUser(userId);

            foreach (SocketGuildUser user in context.Guild.Users)
            {
                if (string.Equals(user.Username, specifiedUser) || string.Equals(user.Nickname, specifiedUser))
                    return user;
            }

            return null;
        }
    }
}