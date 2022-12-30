// -----------------------------------------------------------------------
// <copyright file="TimespanConverter.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.TypeConverters;

using System.Text.RegularExpressions;
using Discord;
using Discord.Interactions;

/// <summary>
/// Converts a string to a <see cref="TimeSpan"/>.
/// </summary>
public partial class TimeSpanConverter : TypeConverter<TimeSpan>
{
    private readonly Dictionary<string, Func<string, TimeSpan>> callback = new();

    private readonly Regex regex = MyRegex();

    /// <summary>
    /// Initializes a new instance of the <see cref="TimeSpanConverter"/> class.
    /// </summary>
    public TimeSpanConverter()
    {
        callback["second"] = Seconds;
        callback["seconds"] = Seconds;
        callback["sec"] = Seconds;
        callback["s"] = Seconds;
        callback["minute"] = Minutes;
        callback["minutes"] = Minutes;
        callback["min"] = Minutes;
        callback["m"] = Minutes;
        callback["hour"] = Hours;
        callback["hours"] = Hours;
        callback["h"] = Hours;
        callback["day"] = Days;
        callback["days"] = Days;
        callback["d"] = Days;
        callback["week"] = Weeks;
        callback["weeks"] = Weeks;
        callback["w"] = Weeks;
        callback["month"] = Months;
        callback["months"] = Months;
    }

    /// <inheritdoc />
    public override ApplicationCommandOptionType GetDiscordType()
        => ApplicationCommandOptionType.String;

    /// <inheritdoc />
    public override Task<TypeConverterResult> ReadAsync(IInteractionContext context, IApplicationCommandInteractionDataOption option, IServiceProvider services)
    {
        string @string = option.Value as string ?? string.Empty;
        if (!TimeSpan.TryParse(@string, out TimeSpan span))
        {
            @string = @string.ToLower().Trim();
            MatchCollection matches = regex.Matches(@string);
            if (matches.Any())
            {
                foreach (Match match in matches)
                {
                    if (callback.TryGetValue(match.Groups[2].Value, out Func<string, TimeSpan>? result))
                        span += result(match.Groups[1].Value);
                }
            }
        }

        return Task.FromResult(TypeConverterResult.FromSuccess(span));
    }

    [GeneratedRegex("(\\d*)\\s*([a-zA-Z]*)\\s*(?:and|,)?\\s*", RegexOptions.Compiled)]
    private static partial Regex MyRegex();

    private static TimeSpan Seconds(string match)
        => new(0, 0, int.Parse(match));

    private static TimeSpan Minutes(string match)
        => new(0, int.Parse(match), 0);

    private static TimeSpan Hours(string match)
        => new(int.Parse(match), 0, 0);

    private static TimeSpan Days(string match)
        => new(int.Parse(match), 0, 0, 0);

    private static TimeSpan Weeks(string match)
        => new(int.Parse(match) * 7, 0, 0, 0);

    private static TimeSpan Months(string match)
        => new(int.Parse(match) * 30, 0, 0, 0);
}