// -----------------------------------------------------------------------
// <copyright file="Program.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the CC BY-SA 3.0 license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot
{
    using System.Threading.Tasks;

    /// <summary>
    /// The main entry point of the bot.
    /// </summary>
    public static class Program
    {
        private static async Task Main(string[] args)
            => await Bot.StartAsync(args);
    }
}