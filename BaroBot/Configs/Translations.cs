// -----------------------------------------------------------------------
// <copyright file="Translations.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the CC BY-SA 3.0 license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Configs
{
    /// <summary>
    /// Miscellaneous translations.
    /// </summary>
    public class Translations
    {
        /// <summary>
        /// Gets or sets the message to send when a command fails to execute.
        /// </summary>
        public string CommandError { get; set; } = "An error occured while processing this command!";

        /// <summary>
        /// Gets or sets the message to put at the bottom of the 'available commands' embed.
        /// </summary>
        public string CommandListFooter { get; set; } = "Type {Prefix}help <command> for more info on a command.";

        /// <summary>
        /// Gets or sets the literal translation for uncategorized.
        /// </summary>
        public string Uncategorized { get; set; } = "Uncategorized";
    }
}