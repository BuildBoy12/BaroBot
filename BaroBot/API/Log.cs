// -----------------------------------------------------------------------
// <copyright file="Log.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.API;

using System;
using Discord;

/// <summary>
/// Handles the sending of messages to the console.
/// </summary>
public static class Log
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
    /// <param name="shouldSend">Whether the log should be sent.</param>
    public static void Debug(object message, bool shouldSend = true)
    {
        if (shouldSend)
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