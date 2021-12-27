// -----------------------------------------------------------------------
// <copyright file="Extensions.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the CC BY-SA 3.0 license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.API
{
    using System.Linq;
    using Discord.WebSocket;

    /// <summary>
    /// Various helpful extension methods.
    /// </summary>
    public static class Extensions
    {
        /// <summary>
        /// Makes the first character in a string capitalized.
        /// </summary>
        /// <param name="input">The string to format.</param>
        /// <returns>The formatted string.</returns>
        public static string FirstCharToUpper(this string input)
        {
            if (string.IsNullOrEmpty(input))
                return string.Empty;

            return input.First().ToString().ToUpper() + input.Substring(1);
        }

        /// <summary>
        /// Formats a string to appear bold on discord.
        /// </summary>
        /// <param name="str">The string to format.</param>
        /// <returns>The formatted string.</returns>
        public static string Bold(this string str)
        {
            if (string.IsNullOrEmpty(str))
                return string.Empty;

            str = "**" + str + "**";
            return str;
        }

        /// <summary>
        /// Formats a string to appear in a code box on discord.
        /// </summary>
        /// <param name="str">The string to format.</param>
        /// <returns>The formatted string.</returns>
        public static string CodeLine(this string str)
        {
            if (string.IsNullOrEmpty(str))
                return string.Empty;

            str = "`" + str + "`";
            return str;
        }

        /// <summary>
        /// Formats a string to appear underlined on discord.
        /// </summary>
        /// <param name="str">The string to format.</param>
        /// <returns>The formatted string.</returns>
        public static string Underline(this string str)
        {
            if (string.IsNullOrEmpty(str))
                return string.Empty;

            str = "__" + str + "__";
            return str;
        }

        /// <summary>
        /// Checks whether a <see cref="SocketGuildUser"/> is a staff member.
        /// </summary>
        /// <param name="user">The user to check.</param>
        /// <returns>A value indicating whether the user is a staff member.</returns>
        public static bool IsStaff(this SocketUser user)
        {
            if (user.IsBot || user.IsWebhook)
                return false;

            foreach (ulong id in Bot.Config.StaffUsers)
            {
                if (user.Id == id)
                    return true;
            }

            SocketGuildUser socketGuildUser = user as SocketGuildUser;
            if (socketGuildUser == null)
                return false;

            foreach (SocketRole role in socketGuildUser.Roles)
            {
                if (Bot.Config.StaffRoles.Contains(role.Id))
                    return true;
            }

            return false;
        }
    }
}