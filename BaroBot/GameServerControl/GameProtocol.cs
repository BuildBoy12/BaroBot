// -----------------------------------------------------------------------
// <copyright file="GameProtocol.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.GameServerControl;

using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

/// <summary>Encodes game operations and validates the host's provider-independent response format.</summary>
internal static class GameProtocol
{
    /// <summary>Indicates that delivery could not be confirmed and the operator should check status.</summary>
    internal const string Unknown = "Host result unknown. Check /server status before repeating any action.";

    /// <summary>Checks a Steam branch token before transport or display.</summary>
    /// <param name="branch">The optional branch name to inspect.</param>
    /// <returns>True only for a single safe token of up to 48 ASCII characters.</returns>
    internal static bool ValidBranch(string? branch) =>
        branch is not null && Regex.IsMatch(branch, @"\A[A-Za-z0-9][A-Za-z0-9_.-]{0,47}\z");

    /// <summary>Encodes an authorized operation. Omitting an empty branch preserves the original protocol.</summary>
    /// <param name="guild">The guild requesting the operation.</param>
    /// <param name="actor">The operator's Discord ID.</param>
    /// <param name="id">The interaction ID used for duplicate suppression.</param>
    /// <param name="name">The server alias.</param>
    /// <param name="action">The selected operation.</param>
    /// <param name="command">The game console line or an empty string.</param>
    /// <param name="branch">The selected branch or an empty string to use host selection.</param>
    /// <returns>The serialized SSH input frame without the terminating newline.</returns>
    internal static string Encode(ulong guild, ulong actor, ulong id, string name, string action, string command, string branch)
    {
        var packet = new Dictionary<string, string>
        {
            ["guild"] = guild.ToString(CultureInfo.InvariantCulture),
            ["actor"] = actor.ToString(CultureInfo.InvariantCulture),
            ["request"] = id.ToString(CultureInfo.InvariantCulture),
            ["name"] = name,
            ["action"] = action,
            ["command"] = command,
        };

        if (branch.Length > 0)
            packet["branch"] = branch;

        return JsonSerializer.Serialize(packet);
    }

    /// <summary>Formats validated provider metadata without copying console output or diagnostic fields.</summary>
    /// <param name="json">The bounded JSON response from the worker.</param>
    /// <returns>A description containing only known states, operations and elapsed time.</returns>
    internal static string Describe(string json)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        string? code = root.GetProperty("code").GetString();
        if (code == "autoupdate")
            return UpdateStatus.Describe(root.GetProperty("automation"), false);
        if (code == "branches")
            return DescribeBranches(root);
        if (code != "status")
        {
            return code switch
            {
                "accepted" => "Request accepted. Use /server status to check the result.",
                "denied" => "The host denied this operation.",
                "invalid_branch" => "The host rejected that branch. Check /server branches and select an allowed name.",
                "busy" => "Another operation is active. Check /server status.",
                "duplicate" => "This interaction was already submitted. Check /server status.",
                "exists" => "Already installed. Use /server start or /server update.",
                "missing" => "This instance has not been installed. Use /server create.",
                "running" => "The server process is already running.",
                "stopped" => "The server process is stopped.",
                _ => Unknown,
            };
        }

        string? game = root.GetProperty("game").GetString();
        string? title = root.TryGetProperty("title", out var label) ? label.GetString() : game;
        string? branch = root.TryGetProperty("branch", out var selected) ? selected.GetString() : string.Empty;
        string? action = root.GetProperty("action").GetString();
        string? result = root.GetProperty("result").GetString();
        string? binding = root.GetProperty("binding").GetString();
        long seconds = root.GetProperty("seconds").GetInt64();
        if (game is null || !Regex.IsMatch(game, @"\A[a-z][a-z0-9-]{0,31}\z") ||
            title is null || !Regex.IsMatch(title, @"\A[A-Za-z0-9][A-Za-z0-9 .:-]{0,47}\z") ||
            (branch != string.Empty && !ValidBranch(branch)) || seconds < 0 || binding is not ("unknown" or "bound" or "unbound") ||
            action is not ("none" or "create" or "start" or "stop" or "restart" or "update" or "console") ||
            result is not ("none" or "pending" or "sent" or "completed" or "failed" or "interrupted"))
            return Unknown;

        string state = root.GetProperty("running").GetBoolean()
            ? $"process running for {seconds / 3600}h {(seconds / 60) % 60}m {seconds % 60}s"
            : root.GetProperty("installed").GetBoolean() ? "stopped" : "not installed";

        string track = string.IsNullOrEmpty(branch) ? string.Empty : $" on `{branch}`";
        string status = $"**{title}**{track} — {state}. Game port {binding}. Last manual request — {action} ({result}).";
        if (!root.TryGetProperty("automation", out var schedule))
            return status;

        string summary = UpdateStatus.Describe(schedule, true);
        return summary.Length == 0 ? status : status + Environment.NewLine + summary;
    }

    /// <summary>Formats the server's approved branch choices and effective release metadata.</summary>
    /// <param name="root">The object returned for a branch query.</param>
    /// <returns>A bounded list of approved names or an indication that branching is unavailable.</returns>
    private static string DescribeBranches(JsonElement root)
    {
        var choices = root.GetProperty("branches");
        if (choices.ValueKind != JsonValueKind.Array || choices.GetArrayLength() > 12)
            return Unknown;
        if (choices.GetArrayLength() == 0)
            return "This server does not support Steam branches.";

        var names = choices.EnumerateArray().Select(item => item.GetString()).ToArray();
        string? initial = root.GetProperty("default").GetString();
        string? installed = root.GetProperty("branch").GetString();
        if (!names.All(ValidBranch) || !names.Contains(initial) || (installed != string.Empty && !ValidBranch(installed)))
            return Unknown;

        string empty = root.TryGetProperty("installed", out var present) && present.GetBoolean()
            ? "unknown (select a branch explicitly)"
            : "not installed";
        string current = installed == string.Empty ? empty : $"`{installed}`";
        string allowed = string.Join(", ", names.Select(name => $"`{name}`"));
        return $"Installed — {current}. Default — `{initial}`. Allowed — {allowed}.";
    }
}
