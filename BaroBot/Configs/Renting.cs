// -----------------------------------------------------------------------
// <copyright file="Renting.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the CC BY-SA 3.0 license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Configs
{
    /// <summary>
    /// Handles the configuration of channel renting.
    /// </summary>
    public class Renting
    {
        /// <summary>
        /// Gets or sets a collection of names that can be given to rented channels.
        /// </summary>
        public string[] Names { get; set; } =
        {
            "$Name's Special Hell",
        };
    }
}