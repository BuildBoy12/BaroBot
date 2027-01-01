// -----------------------------------------------------------------------
// <copyright file="FormattingStripper.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.API;

using System.Text.RegularExpressions;

/// <summary>
/// Handles the stripping of formatting from messages.
/// </summary>
public static partial class FormattingStripper
{
    /// <summary>
    /// Strips standard formatting that may be used in discord messages.
    /// </summary>
    /// <param name="input">The string to strip.</param>
    /// <returns>The input string stripped of formatting.</returns>
    public static string Strip(this string input)
    {
        return input.StripBold()
            .StripItalics()
            .StripStrikethrough()
            .StripUnderlines();
    }

    /// <summary>
    /// Removes paired bold delimiters from Discord text.
    /// </summary>
    /// <param name="input">The message text to process.</param>
    /// <returns>The text with the contents of each bold span preserved.</returns>
    private static string StripBold(this string input) => StripBoldPattern().Replace(input, "$1");

    /// <summary>
    /// Removes paired italic delimiters from Discord text.
    /// </summary>
    /// <param name="input">The message text to process.</param>
    /// <returns>The text with the contents of each italic span preserved.</returns>
    private static string StripItalics(this string input)
    {
        input = StripAsteriskItalicsPattern().Replace(input, "$1");
        return StripUnderscoreItalicsPattern().Replace(input, "$1");
    }

    /// <summary>
    /// Removes paired strikethrough delimiters from Discord text.
    /// </summary>
    /// <param name="input">The message text to process.</param>
    /// <returns>The text with the contents of each strikethrough span preserved.</returns>
    private static string StripStrikethrough(this string input) => StripStrikethroughPattern().Replace(input, "$1");

    /// <summary>
    /// Removes paired underline delimiters from Discord text.
    /// </summary>
    /// <param name="input">The message text to process.</param>
    /// <returns>The text with the contents of each underline span preserved.</returns>
    private static string StripUnderlines(this string input) => StripUnderlinePattern().Replace(input, "$1");

    /// <summary>
    /// Matches text enclosed by double asterisks.
    /// </summary>
    /// <returns>The generated regular expression with the enclosed text in its first capture group.</returns>
    [GeneratedRegex("\\*\\*(.+?)\\*\\*")]
    private static partial Regex StripBoldPattern();

    /// <summary>
    /// Matches text enclosed by single asterisks.
    /// </summary>
    /// <returns>The generated regular expression with the enclosed text in its first capture group.</returns>
    [GeneratedRegex("\\*(.+?)\\*")]
    private static partial Regex StripAsteriskItalicsPattern();

    /// <summary>
    /// Matches text enclosed by double tildes.
    /// </summary>
    /// <returns>The generated regular expression with the enclosed text in its first capture group.</returns>
    [GeneratedRegex("~~(.+?)~~")]
    private static partial Regex StripStrikethroughPattern();

    /// <summary>
    /// Matches text enclosed by single underscores.
    /// </summary>
    /// <returns>The generated regular expression with the enclosed text in its first capture group.</returns>
    [GeneratedRegex("_(.+?)_")]
    private static partial Regex StripUnderscoreItalicsPattern();

    /// <summary>
    /// Matches text enclosed by double underscores.
    /// </summary>
    /// <returns>The generated regular expression with the enclosed text in its first capture group.</returns>
    [GeneratedRegex("__(.+?)__")]
    private static partial Regex StripUnderlinePattern();
}
