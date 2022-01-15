// -----------------------------------------------------------------------
// <copyright file="RoleCommand.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the CC BY-SA 3.0 license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Commands
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading.Tasks;
    using BaroBot.API;
    using Discord;
    using Discord.Commands;
    using Discord.WebSocket;

    /// <inheritdoc/>
    public class RoleCommand : Command
    {
        /// <inheritdoc/>
        public override bool IsEnabled { get; set; } = true;

        /// <inheritdoc/>
        public override string Name { get; set; } = "role";

        /// <inheritdoc/>
        public override string[] Aliases { get; set; } = Array.Empty<string>();

        /// <inheritdoc/>
        public override string Syntax { get; set; } = "Syntax: {Prefix}role <Role Name>";

        /// <inheritdoc/>
        public override string Description { get; set; } = "Gives a category role to a user.";

        /// <inheritdoc/>
        public override bool IsStaff { get; set; } = false;

        /// <inheritdoc/>
        public override string Category { get; set; } = "Base";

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
                await ShowAvailableRoles(context);
                return;
            }

            string name = string.Join(' ', arguments);
            Category category = API.Category.Get(name);
            if (category == null || category.GuildId != guild.Id)
            {
                await ShowAvailableRoles(context);
                return;
            }

            SocketRole role = guild.GetRole(category.RoleId);
            if (role == null)
            {
                await context.Message.ReplyAsync("Unable to get the role!");
                return;
            }

            await guild.DownloadUsersAsync();
            SocketGuildUser socketGuildUser = guild.GetUser(context.User.Id);
            if (socketGuildUser.Roles.Contains(role))
            {
                await socketGuildUser.RemoveRoleAsync(role);
                await context.Message.ReplyAsync("Role removed successfully.");
            }
            else
            {
                await socketGuildUser.AddRoleAsync(role);
                await context.Message.ReplyAsync("Role added successfully.");
            }
        }

        private static async Task ShowAvailableRoles(SocketCommandContext context)
        {
            IEnumerable<string> availableRoles = API.Category.GetAll()
                .Where(category => category.GuildId == context.Guild.Id)
                .Select(category => category.Name)
                .OrderBy(name => name, StringComparer.OrdinalIgnoreCase);

            await context.Message.ReplyAsync(embed: new EmbedBuilder()
                .WithTitle("Available Roles")
                .WithDescription(string.Join(Environment.NewLine, availableRoles))
                .WithColor(Color.Red)
                .WithFooter($"Type {Bot.Config.Prefix}role <role> to give or remove a role.").Build());
        }
    }
}