// -----------------------------------------------------------------------
// <copyright file="Command.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the CC BY-SA 3.0 license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.API
{
    using System;
    using System.Collections.Generic;
    using System.Threading.Tasks;
    using Discord.Commands;

    /// <summary>
    /// Represents how a command should be set up.
    /// </summary>
    public abstract class Command
    {
        private static readonly Dictionary<string, Command> Commands = new Dictionary<string, Command>();
        private static readonly Dictionary<string, string> CommandAliases = new Dictionary<string, string>();

        /// <summary>
        /// Gets or sets a value indicating whether the command is enabled.
        /// </summary>
        public abstract bool IsEnabled { get; set; }

        /// <summary>
        /// Gets or sets the name of the command.
        /// </summary>
        public abstract string Name { get; set; }

        /// <summary>
        /// Gets or sets all aliases of a command.
        /// </summary>
        public abstract string[] Aliases { get; set; }

        /// <summary>
        /// Gets or sets the syntax of the command.
        /// </summary>
        public abstract string Syntax { get; set; }

        /// <summary>
        /// Gets or sets the description to show in help menus.
        /// </summary>
        public abstract string Description { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether the command should only be usable by whitelisted roles.
        /// </summary>
        public abstract bool IsStaff { get; set; }

        /// <summary>
        /// Gets or sets the category the command belongs in.
        /// </summary>
        public abstract string Category { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether the command should be displayed in the help menu.
        /// </summary>
        public virtual bool IsHidden { get; set; }

        /// <summary>
        /// Gets a sorted collection of all enabled commands.
        /// </summary>
        protected static SortedList<string, List<Command>> AvailableCommands { get; } = new SortedList<string, List<Command>>();

        /// <summary>
        /// Gets a command with the name that matches the provided string.
        /// </summary>
        /// <param name="query">The name of the command to find.</param>
        /// <returns>The found command or null if one is not found.</returns>
        public static Command Get(string query)
        {
            if (CommandAliases.TryGetValue(query, out string commandName))
                query = commandName;

            if (Commands.TryGetValue(query, out Command command))
                return command;

            return null;
        }

        /// <summary>
        /// Organizes all commands in the <see cref="Commands"/> command collection into the <see cref="AvailableCommands"/> collection.
        /// </summary>
        public static void ReloadCommands()
        {
            ClearCommands();
            RegisterCommands();
            BuildAvailableCommands();
        }

        /// <summary>
        /// Runs the associated method.
        /// </summary>
        /// <param name="arguments">The arguments provided by the user.</param>
        /// <param name="context">The context of the message.</param>
        /// <returns>A <see cref="Task"/> representing the result of the asynchronous operation.</returns>
        public abstract Task Run(ArraySegment<string> arguments, SocketCommandContext context);

        /// <summary>
        /// Attempts to register the command.
        /// </summary>
        /// <returns>Whether the command was successfully registered.</returns>
        public bool TryRegister()
        {
            if (CommandNameTaken(Name))
            {
                Logger.Error($"A command with the name {Name} has already been registered!");
                return false;
            }

            Commands.Add(Name, this);
            if (Aliases == null || Aliases.Length == 0)
                return true;

            foreach (string alias in Aliases)
            {
                if (string.IsNullOrEmpty(alias))
                    continue;

                if (CommandNameTaken(alias))
                {
                    Logger.Error($"A command with the name {alias} has already been registered!");
                    continue;
                }

                CommandAliases.Add(alias, Name);
            }

            return true;
        }

        private static bool CommandNameTaken(string name) => Commands.ContainsKey(name) || CommandAliases.ContainsKey(name);

        private static void ClearCommands()
        {
            AvailableCommands.Clear();
            Commands.Clear();
            CommandAliases.Clear();
        }

        private static void RegisterCommands()
        {
            var commands = Bot.Config.Commands;
            commands.EmilCommand.TryRegister();
            commands.GenerateCategoryCommand.TryRegister();
            commands.HelpCommand.TryRegister();
            commands.PingCommand.TryRegister();
            commands.ReloadCommand.TryRegister();
            commands.RemoveCategoryCommand.TryRegister();
            commands.RentGeneratorCommand.TryRegister();
            commands.RoleCommand.TryRegister();
            commands.UserInfoCommand.TryRegister();
        }

        private static void BuildAvailableCommands()
        {
            foreach (Command command in Commands.Values)
            {
                if (!command.IsEnabled)
                    continue;

                command.Category ??= string.Empty;
                if (!AvailableCommands.ContainsKey(command.Category))
                    AvailableCommands.Add(command.Category, new List<Command>());

                AvailableCommands[command.Category].Add(command);
            }
        }
    }
}