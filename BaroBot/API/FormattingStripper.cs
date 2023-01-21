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

    private static string StripBold(this string input) => StripBoldPattern().Replace(input, "$1");

    private static string StripItalics(this string input)
    {
        input = StripAsteriskItalicsPattern().Replace(input, "$1");
        return StripUnderscoreItalicsPattern().Replace(input, "$1");
    }

    private static string StripStrikethrough(this string input) => StripStrikethroughPattern().Replace(input, "$1");

    private static string StripUnderlines(this string input) => StripUnderlinePattern().Replace(input, "$1");

    [GeneratedRegex("\\*\\*(.+?)\\*\\*")]
    private static partial Regex StripBoldPattern();

    [GeneratedRegex("\\*(.+?)\\*")]
    private static partial Regex StripAsteriskItalicsPattern();

    [GeneratedRegex("~~(.+?)~~")]
    private static partial Regex StripStrikethroughPattern();

    [GeneratedRegex("_(.+?)_")]
    private static partial Regex StripUnderscoreItalicsPattern();

    [GeneratedRegex("__(.+?)__")]
    private static partial Regex StripUnderlinePattern();
}