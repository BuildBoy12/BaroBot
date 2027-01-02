// -----------------------------------------------------------------------
// <copyright file="UpdateStatus.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.GameServerControl;

using System.Text.Json;
using System.Text.RegularExpressions;

/// <summary>Formats only recognized host schedule fields for the private Discord response.</summary>
internal static class UpdateStatus
{
    /// <summary>Describes a slot's automatic update policy and most recent build check.</summary>
    /// <param name="data">The schedule returned by the authenticated host.</param>
    /// <param name="brief">Whether to return only the short summary for the ordinary server status command.</param>
    /// <returns>A private operational summary, an empty string for an irrelevant summary or a safe fallback.</returns>
    internal static string Describe(JsonElement data, bool brief)
    {
        string? mode = data.GetProperty("mode").GetString();
        if (mode == "unsupported")
            return brief ? string.Empty : "This game does not support automatic Steam updates.";
        if (mode == "disabled")
            return "Automatic updates are disabled by the host.";
        if (mode is not ("enabled" or "paused"))
            return GameProtocol.Unknown;

        string? result = data.GetProperty("phase").GetString() switch
        {
            "idle" => "no checks yet",
            "checking" => "checking Steam",
            "current" => "already current",
            "older" => "Steam reported an older build, skipped",
            "downloading" => "staging a new build",
            "notice" => "waiting after the player notice",
            "applying" => "switching releases",
            "verifying" => "checking the new game port",
            "applied" => "update applied",
            "deferred" => "update deferred",
            "failed" => "check or update failed, inspect the host journal",
            "interrupted" => "operation interrupted, check the server",
            _ => null,
        };
        if (result is null)
            return GameProtocol.Unknown;

        string summary = $"Automatic updates {mode} — {result}.";
        if (brief)
            return summary;

        int interval = data.GetProperty("interval").GetInt32();
        long last = data.GetProperty("checked").GetInt64();
        long local = data.GetProperty("local").GetInt64();
        long remote = data.GetProperty("remote").GetInt64();
        string? branch = data.GetProperty("branch").GetString();
        string? window = data.GetProperty("window").GetString();
        string? zone = data.GetProperty("timezone").GetString();
        if (interval is < 5 or > 1440 || last is < 0 or > 253402300799 || local < 0 || remote < 0 ||
            (branch != string.Empty && !GameProtocol.ValidBranch(branch)) ||
            zone is null || !Regex.IsMatch(zone, @"\A[A-Za-z][A-Za-z0-9_+/-]{0,63}\z") ||
            window is null || !Regex.IsMatch(window, @"\A(?:always|[0-9]{2}:[0-9]{2}-[0-9]{2}:[0-9]{2})\z"))
            return GameProtocol.Unknown;

        string policy = data.GetProperty("restart").GetBoolean() ? "running servers may restart" : "stopped servers only";
        string schedule = $"Check every {interval} min during {window} ({zone}), {policy}.";
        if (last == 0)
            return $"{summary}\n{schedule}";

        string track = string.IsNullOrEmpty(branch) ? string.Empty : $" on `{branch}`";
        string installed = local == 0 ? "unknown" : local.ToString(System.Globalization.CultureInfo.InvariantCulture);
        string offered = remote == 0 ? "unknown" : remote.ToString(System.Globalization.CultureInfo.InvariantCulture);
        return $"{summary}\n{schedule}\nLast check <t:{last}:R>{track} — local {installed}, Steam {offered}.";
    }
}
