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
    private readonly Dictionary<string, Func<string, TimeSpan>> _callback = new();
    private readonly Regex _regex = MyRegex();

    /// <summary>
    /// Initializes a new instance of the <see cref="TimeSpanConverter"/> class.
    /// </summary>
    public TimeSpanConverter()
    {
        _callback["second"] = Seconds;
        _callback["seconds"] = Seconds;
        _callback["sec"] = Seconds;
        _callback["s"] = Seconds;
        _callback["minute"] = Minutes;
        _callback["minutes"] = Minutes;
        _callback["min"] = Minutes;
        _callback["m"] = Minutes;
        _callback["hour"] = Hours;
        _callback["hours"] = Hours;
        _callback["h"] = Hours;
        _callback["day"] = Days;
        _callback["days"] = Days;
        _callback["d"] = Days;
        _callback["week"] = Weeks;
        _callback["weeks"] = Weeks;
        _callback["w"] = Weeks;
        _callback["month"] = Months;
        _callback["months"] = Months;
    }

    /// <summary>
    /// Identifies the Discord option type used for duration input.
    /// </summary>
    /// <returns>The string application command option type.</returns>
    public override ApplicationCommandOptionType GetDiscordType()
        => ApplicationCommandOptionType.String;

    /// <summary>
    /// Parses a duration from a standard time span or a sequence of quantities and units.
    /// </summary>
    /// <param name="context">The interaction providing the duration.</param>
    /// <param name="option">The option containing the duration text.</param>
    /// <param name="services">The services available for conversion.</param>
    /// <returns>A task that returns the parsed duration in a converter result. Unrecognized units contribute no time.</returns>
    public override Task<TypeConverterResult> ReadAsync(IInteractionContext context, IApplicationCommandInteractionDataOption option, IServiceProvider services)
    {
        string @string = option.Value as string ?? string.Empty;
        if (!TimeSpan.TryParse(@string, out TimeSpan span))
        {
            @string = @string.ToLower().Trim();
            MatchCollection matches = _regex.Matches(@string);
            if (matches.Any())
            {
                foreach (Match match in matches)
                {
                    if (_callback.TryGetValue(match.Groups[2].Value, out Func<string, TimeSpan>? result))
                        span += result(match.Groups[1].Value);
                }
            }
        }

        return Task.FromResult(TypeConverterResult.FromSuccess(span));
    }

    /// <summary>
    /// Matches numeric quantities followed by duration units.
    /// </summary>
    /// <returns>The generated expression that captures the quantity and its unit separately.</returns>
    [GeneratedRegex("(\\d*)\\s*([a-zA-Z]*)\\s*(?:and|,)?\\s*", RegexOptions.Compiled)]
    private static partial Regex MyRegex();

    /// <summary>
    /// Converts a whole number of seconds to a time span.
    /// </summary>
    /// <param name="match">The numeric portion of the matched duration.</param>
    /// <returns>A duration representing the specified number of seconds.</returns>
    private static TimeSpan Seconds(string match)
        => new(0, 0, int.Parse(match));

    /// <summary>
    /// Converts a whole number of minutes to a time span.
    /// </summary>
    /// <param name="match">The numeric portion of the matched duration.</param>
    /// <returns>A duration representing the specified number of minutes.</returns>
    private static TimeSpan Minutes(string match)
        => new(0, int.Parse(match), 0);

    /// <summary>
    /// Converts a whole number of hours to a time span.
    /// </summary>
    /// <param name="match">The numeric portion of the matched duration.</param>
    /// <returns>A duration representing the specified number of hours.</returns>
    private static TimeSpan Hours(string match)
        => new(int.Parse(match), 0, 0);

    /// <summary>
    /// Converts a whole number of days to a time span.
    /// </summary>
    /// <param name="match">The numeric portion of the matched duration.</param>
    /// <returns>A duration representing the specified number of days.</returns>
    private static TimeSpan Days(string match)
        => new(int.Parse(match), 0, 0, 0);

    /// <summary>
    /// Converts a whole number of weeks to a time span.
    /// </summary>
    /// <param name="match">The numeric portion of the matched duration.</param>
    /// <returns>A duration of seven days per week.</returns>
    private static TimeSpan Weeks(string match)
        => new(int.Parse(match) * 7, 0, 0, 0);

    /// <summary>
    /// Converts a whole number of months to a time span.
    /// </summary>
    /// <param name="match">The numeric portion of the matched duration.</param>
    /// <returns>A duration of thirty days per month.</returns>
    private static TimeSpan Months(string match)
        => new(int.Parse(match) * 30, 0, 0, 0);
}
