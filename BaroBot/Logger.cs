// -----------------------------------------------------------------------
// <copyright file="Logger.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the CC BY-SA 3.0 license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot
{
    using System;
    using Discord;

    /// <summary>
    /// Handles the sending of messages to the console.
    /// </summary>
    public static class Logger
    {
        /// <summary>
        /// Sends a message marked with an <see cref="LogSeverity.Info"/> flair.
        /// </summary>
        /// <param name="message">The message to be sent to the console.</param>
        public static void Info(object message) => Send(message, LogSeverity.Info);

        /// <summary>
        /// Sends a message marked with a <see cref="LogSeverity.Debug"/> flair.
        /// </summary>
        /// <param name="message">The message to be sent to the console.</param>
        public static void Debug(object message)
        {
            if (Bot.Config.Debug)
                Send(message, LogSeverity.Debug);
        }

        /// <summary>
        /// Sends a message marked with an <see cref="LogSeverity.Info"/> flair.
        /// </summary>
        /// <param name="message">The message to be sent to the console.</param>
        public static void Warn(object message) => Send(message, LogSeverity.Warning);

        /// <summary>
        /// Sends a message marked with an <see cref="LogSeverity.Error"/> flair.
        /// </summary>
        /// <param name="message">The message to be sent to the console.</param>
        public static void Error(object message) => Send(message, LogSeverity.Error);

        private static void Send(object message, LogSeverity type)
        {
            Console.WriteLine(new LogMessage(type, type.ToString().ToUpper(), message.ToString()));
        }
    }
}