// -----------------------------------------------------------------------
// <copyright file="Extensions.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.API;

/// <summary>
/// Various extension methods.
/// </summary>
public static class Extensions
{
    /// <summary>
    /// Formats a string to appear bold on discord.
    /// </summary>
    /// <param name="str">The string to format.</param>
    /// <returns>The formatted string.</returns>
    public static string Bold(this string str) => string.IsNullOrEmpty(str) ? string.Empty : $"**{str}**";

    /// <summary>
    /// Formats a string to appear underlined on discord.
    /// </summary>
    /// <param name="str">The string to format.</param>
    /// <returns>The formatted string.</returns>
    public static string Underline(this string str) => string.IsNullOrEmpty(str) ? string.Empty : $"__{str}__";

    /// <summary>
    /// Formats a string to appear crossed out on discord.
    /// </summary>
    /// <param name="str">The string to format.</param>
    /// <returns>The formatted string.</returns>
    public static string Strikethrough(this string str) => string.IsNullOrEmpty(str) ? string.Empty : $"~~{str}~~";

    /// <summary>
    /// Makes the first character in a string capitalized.
    /// </summary>
    /// <param name="input">The string to format.</param>
    /// <returns>The formatted string.</returns>
    public static string FirstCharToUpper(this string input)
    {
        if (string.IsNullOrEmpty(input))
            return string.Empty;

        return char.ToUpper(input[0]) + input[1..];
    }
}