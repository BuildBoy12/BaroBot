// -----------------------------------------------------------------------
// <copyright file="Extensions.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the CC BY-SA 3.0 license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.API
{
    using System;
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

        /// <summary>
        /// Gets the element at the specified index.
        /// </summary>
        /// <param name="segment">The segment to get the element from.</param>
        /// <param name="index">The index of the element.</param>
        /// <typeparam name="T">The <see cref="Type"/> of the array.</typeparam>
        /// <returns>The element at the specified index with respect to the <see cref="ArraySegment{T}"/>'s <see cref="ArraySegment{T}.Offset"/>.</returns>
        public static T At<T>(this ArraySegment<T> segment, int index)
        {
            if (segment.Array == null)
                throw new ArgumentNullException(nameof(segment));
            return segment.Array[segment.Offset + index];
        }

        /// <summary>
        /// Creates a new <see cref="ArraySegment{T}"/> based off of an <see cref="Array"/>.
        /// </summary>
        /// <param name="array">The array to make the segment from.</param>
        /// <param name="offset">The offset of the segment.</param>
        /// <typeparam name="T">The <see cref="Type"/> of the array.</typeparam>
        /// <returns>The new <see cref="ArraySegment{T}"/> based off of the provided <see cref="Array"/>.</returns>
        public static ArraySegment<T> Segment<T>(this T[] array, int offset) => new ArraySegment<T>(array, offset, array.Length - offset);
    }
}