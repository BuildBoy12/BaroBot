// -----------------------------------------------------------------------
// <copyright file="GenerateCategoryCommand.cs" company="Build">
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
    using Discord.Rest;
    using Discord.WebSocket;

    /// <inheritdoc/>
    public class GenerateCategoryCommand : Command
    {
        /// <inheritdoc/>
        public override bool IsEnabled { get; set; } = true;

        /// <inheritdoc/>
        public override string Name { get; set; } = "generatecategory";

        /// <inheritdoc/>
        public override string[] Aliases { get; set; } = { "generate", "gc" };

        /// <inheritdoc/>
        public override string Syntax { get; set; } = "Syntax: {Prefix}generate <Name>";

        /// <inheritdoc/>
        public override string Description { get; set; } = "Generates a game category based off of a provided name.";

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
            if (API.Category.Get(name) != null)
            {
                await context.Message.ReplyAsync("A category with this name already exists!");
                return;
            }

            RestRole role = await guild.CreateRoleAsync(name, isMentionable: true, permissions: GuildPermissions.None);

            RestCategoryChannel category = await guild.CreateCategoryChannelAsync(name);
            RestTextChannel textChannel = await guild.CreateTextChannelAsync("game-owners", properties =>
            {
                properties.CategoryId = category.Id;
            });

            await textChannel.AddPermissionOverwriteAsync(guild.EveryoneRole, new OverwritePermissions(viewChannel: PermValue.Deny));
            await textChannel.AddPermissionOverwriteAsync(role, new OverwritePermissions(viewChannel: PermValue.Allow));

            RestVoiceChannel voiceChannel = await guild.CreateVoiceChannelAsync("Main Chat", properties =>
            {
                properties.CategoryId = category.Id;
            });

            await voiceChannel.AddPermissionOverwriteAsync(guild.EveryoneRole, new OverwritePermissions(viewChannel: PermValue.Deny));
            await voiceChannel.AddPermissionOverwriteAsync(role, new OverwritePermissions(viewChannel: PermValue.Allow));

            API.Category.Add(category, role);

            await context.Message.ReplyAsync("Done!");
        }
    }
}