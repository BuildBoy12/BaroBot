// -----------------------------------------------------------------------
// <copyright file="Extensions.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.API;

using Discord;
using Discord.WebSocket;

/// <summary>
/// Various extension methods.
/// </summary>
public static class Extensions
{
    /// <summary>
    /// Checks whether a <see cref="SocketGuildUser"/> is a staff member.
    /// </summary>
    /// <param name="socketUser">The user to check.</param>
    /// <returns>A value indicating whether the user is a staff member.</returns>
    public static bool IsStaff(this SocketUser socketUser)
    {
        if (socketUser.IsBot || socketUser.IsWebhook)
            return false;

        return socketUser is SocketGuildUser socketGuildUser &&
               (socketGuildUser.GuildPermissions.Has(GuildPermission.Administrator) || socketGuildUser.Roles.Any(role => role.Id == 561315029211938827));
    }

    /// <summary>
    /// Formats a string to appear bold on discord.
    /// </summary>
    /// <param name="str">The string to format.</param>
    /// <returns>The formatted string.</returns>
    public static string Bold(this string str) => string.IsNullOrEmpty(str) ? string.Empty : $"**{str}**";

    /// <summary>
    /// Makes the first character in a string capitalized.
    /// </summary>
    /// <param name="input">The string to format.</param>
    /// <returns>The formatted string.</returns>
    public static string FirstCharToUpper(this string input)
    {
        if (string.IsNullOrEmpty(input))
            return string.Empty;

        return string.Concat(input.First().ToString().ToUpper(), input.AsSpan(1));
    }
}