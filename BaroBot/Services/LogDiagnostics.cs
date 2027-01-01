// -----------------------------------------------------------------------
// <copyright file="LogDiagnostics.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Services;

using System.Diagnostics;
using System.Runtime.ExceptionServices;
using Discord.Net;
using MySql.Data.MySqlClient;

/// <summary>Preserves diagnostic frames while removing third-party messages, SQL, URLs and payloads.</summary>
internal static class LogDiagnostics
{
    /// <summary>Creates an exception suitable for providers that serialize every inner exception.</summary>
    /// <param name="error">The failure to describe without copying request data or exception messages.</param>
    /// <returns>A sanitized exception retaining type names, numeric error codes and stack frames.</returns>
    internal static Exception Sanitize(Exception error) => Copy(error, 0);

    /// <summary>Copies a bounded chain of causes without retaining references to sensitive exceptions.</summary>
    /// <param name="error">The current exception in the chain.</param>
    /// <param name="depth">The number of enclosing exceptions already captured.</param>
    /// <returns>An exception containing only safe diagnostic information.</returns>
    private static Exception Copy(Exception error, int depth)
    {
        string description = error.GetType().FullName ?? error.GetType().Name;
        description += error switch
        {
            MySqlException mysql => $" (MySQL {mysql.Number})",
            HttpException discord => $" (HTTP {(int)discord.HttpCode}, Discord {(int?)discord.DiscordCode})",
            _ => string.Empty,
        };

        var inner = depth < 7 && error.InnerException is { } cause ? Copy(cause, depth + 1) : null;
        var sanitized = new Exception(description, inner);
        if (error.StackTrace is not null)
            ExceptionDispatchInfo.SetRemoteStackTrace(sanitized, new StackTrace(error, false).ToString());

        return sanitized;
    }
}
