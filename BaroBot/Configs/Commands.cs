// -----------------------------------------------------------------------
// <copyright file="Commands.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the CC BY-SA 3.0 license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Configs
{
    using BaroBot.Commands;

    /// <summary>
    /// Handles the configuration of executable commands.
    /// </summary>
    public class Commands
    {
        /// <summary>
        /// Gets or sets a configurable <see cref="Commands.EmilCommand"/> instance.
        /// </summary>
        public EmilCommand EmilCommand { get; set; } = new EmilCommand();

        /// <summary>
        /// Gets or sets a configurable <see cref="Commands.GenerateCategoryCommand"/> instance.
        /// </summary>
        public GenerateCategoryCommand GenerateCategoryCommand { get; set; } = new GenerateCategoryCommand();

        /// <summary>
        /// Gets or sets a configurable <see cref="Commands.HelpCommand"/> instance.
        /// </summary>
        public HelpCommand HelpCommand { get; set; } = new HelpCommand();

        /// <summary>
        /// Gets or sets a configurable <see cref="Commands.PingCommand"/> instance.
        /// </summary>
        public PingCommand PingCommand { get; set; } = new PingCommand();

        /// <summary>
        /// Gets or sets a configurable <see cref="ReloadCommand"/> instance.
        /// </summary>
        public ReloadCommand ReloadCommand { get; set; } = new ReloadCommand();

        /// <summary>
        /// Gets or sets a configurable <see cref="RemoveCategoryCommand"/> instance.
        /// </summary>
        public RemoveCategoryCommand RemoveCategoryCommand { get; set; } = new RemoveCategoryCommand();

        /// <summary>
        /// Gets or sets a configurable <see cref="RentGeneratorCommand"/> instance.
        /// </summary>
        public RentGeneratorCommand RentGeneratorCommand { get; set; } = new RentGeneratorCommand();

        /// <summary>
        /// Gets or sets a configurable <see cref="RoleCommand"/> instance.
        /// </summary>
        public RoleCommand RoleCommand { get; set; } = new RoleCommand();

        /// <summary>
        /// Gets or sets a configurable <see cref="UserInfoCommand"/> instance.
        /// </summary>
        public UserInfoCommand UserInfoCommand { get; set; } = new UserInfoCommand();
    }
}