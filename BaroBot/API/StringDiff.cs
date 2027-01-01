// -----------------------------------------------------------------------
// <copyright file="StringDiff.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.API;

using System.Text;

/// <summary>
/// Managers for handling diffs between strings.
/// </summary>
public static class StringDiff
{
    /// <summary>
    /// Specifies how to highlight a changed word.
    /// </summary>
    private enum FormatType
    {
        /// <summary>Marks text added in the edited message.</summary>
        Insert,

        /// <summary>Marks text absent from the edited message.</summary>
        Remove,
    }

    /// <summary>
    /// Creates formatted versions of the source and current strings.
    /// </summary>
    /// <param name="source">The first string.</param>
    /// <param name="current">The second string.</param>
    /// <returns>Formatted versions of the provided strings that show deletions and insertions.</returns>
    public static (string FormattedSource, string FormattedCurrent) Formatted(string source, string current)
    {
        if (string.IsNullOrEmpty(source))
            return (source, current);

        if (string.Equals(source, current))
            return (source, current);

        string[] splitSource = source.Split(' ');
        string[] splitCurrent = current.Split(' ');

        StringBuilder formattedSource = new StringBuilder(source.Length);
        StringBuilder formattedCurrent = new StringBuilder(current.Length);
        int higherLength = Math.Max(splitSource.Length, splitCurrent.Length);

        for (int i = 0; i < higherLength; i++)
        {
            if (splitSource.Length <= i)
            {
                formattedCurrent.AppendFormat("{0} ", Format(splitCurrent[i], FormatType.Insert));
                continue;
            }

            if (splitCurrent.Length <= i)
            {
                formattedSource.AppendFormat("{0} ", Format(splitSource[i], FormatType.Remove));
                continue;
            }

            bool isEqual = string.Equals(splitSource[i], splitCurrent[i]);
            formattedSource.AppendFormat("{0} ", isEqual ? splitSource[i] : Format(splitSource[i], FormatType.Remove));
            formattedCurrent.AppendFormat("{0} ", isEqual ? splitCurrent[i] : Format(splitCurrent[i], FormatType.Insert));
        }

        return (formattedSource.ToString().TrimEnd(), formattedCurrent.ToString().TrimEnd());
    }

    /// <summary>
    /// Highlights a word according to its role in the edit.
    /// </summary>
    /// <param name="str">The word to format.</param>
    /// <param name="formatType">The kind of change to highlight.</param>
    /// <returns>The word in bold with an underline for an insertion or strikethrough for a removal.</returns>
    private static string Format(string str, FormatType formatType)
    {
        switch (formatType)
        {
            case FormatType.Insert:
                return str.Bold().Underline();
            case FormatType.Remove:
                return str.Bold().Strikethrough();
            default:
                return str;
        }
    }
}
