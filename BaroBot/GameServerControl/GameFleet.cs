// -----------------------------------------------------------------------
// <copyright file="GameFleet.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.GameServerControl;

using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

/// <summary>Resolves guild-scoped aliases and authorizes operations before connecting to a game host.</summary>
public sealed class GameFleet
{
    private readonly GameTarget[] _targets;
    private readonly SemaphoreSlim _connections = new(8, 8);

    /// <summary>Initializes a new instance of the <see cref="GameFleet"/> class from the private host inventory.</summary>
    public GameFleet()
        : this(Load())
    {
    }

    /// <summary>Initializes a new instance of the <see cref="GameFleet"/> class with an explicit inventory.</summary>
    /// <param name="targets">The configured game instances with separate keys and operator lists.</param>
    /// <exception cref="InvalidDataException">A server entry is incomplete, ambiguous or unsafe.</exception>
    internal GameFleet(GameTarget[] targets)
    {
        if (targets.Any(target => target is null || !Valid(target)) ||
            targets.DistinctBy(target => (target.GuildId, target.Name)).Count() != targets.Length ||
            targets.DistinctBy(target => target.KeyPath).Count() != targets.Length)
            throw new InvalidDataException("Check game host addresses, access lists, aliases and key paths.");

        _targets = targets;
    }

    /// <summary>Checks a single console line against the game host's size and terminal input restrictions.</summary>
    /// <param name="line">The proposed game console input.</param>
    /// <returns>True for one nonempty line of at most 512 UTF-8 bytes without control characters.</returns>
    internal static bool ValidCommand(string line) =>
        !string.IsNullOrWhiteSpace(line) && Encoding.UTF8.GetByteCount(line) <= 512 &&
        line.EnumerateRunes().All(rune => Rune.GetUnicodeCategory(rune) is not
            (UnicodeCategory.Control or UnicodeCategory.Format or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator));

    /// <summary>Lists the server aliases visible to a particular operator in the current guild.</summary>
    /// <param name="guild">The requesting guild ID.</param>
    /// <param name="actor">The requesting user ID.</param>
    /// <returns>A list of accessible aliases without network addresses or key paths.</returns>
    internal string List(ulong guild, ulong actor)
    {
        var names = _targets.Where(target => target.GuildId == guild && target.Operators.Contains(actor))
            .Select(target => target.Name).Order(StringComparer.Ordinal).ToArray();
        if (names.Length == 0)
            return "No game servers are available to you here.";

        return string.Join(", ", names.Take(75)) + (names.Length > 75 ? " …" : string.Empty);
    }

    /// <summary>Resolves an operation without revealing whether an inaccessible server exists.</summary>
    /// <param name="guild">The requesting guild ID.</param>
    /// <param name="actor">The requesting user ID.</param>
    /// <param name="name">The exact configured server alias.</param>
    /// <param name="action">The requested game operation.</param>
    /// <returns>The authorized target or <see langword="null"/> if access is denied.</returns>
    internal GameTarget? Resolve(ulong guild, ulong actor, string name, string action)
    {
        if (action is not ("status" or "branches" or "autoupdate" or "pauseupdates" or "resumeupdates" or
            "create" or "start" or "stop" or "restart" or "update" or "console"))
            return null;

        return _targets.SingleOrDefault(target => target.GuildId == guild && target.Name == name &&
            target.Operators.Contains(actor) && (action != "console" || target.ConsoleUsers.Contains(actor)));
    }

    /// <summary>Submits one authorized operation and never retries an ambiguous delivery.</summary>
    /// <param name="guild">The requesting guild ID.</param>
    /// <param name="actor">The requesting user ID.</param>
    /// <param name="id">The Discord interaction ID used to suppress duplicate operations.</param>
    /// <param name="name">The server alias in this guild.</param>
    /// <param name="action">The lifecycle action or console operation.</param>
    /// <param name="command">A single game console line or the empty string.</param>
    /// <param name="branch">An optional approved Steam branch for create and update.</param>
    /// <returns>A private operational message suitable for the requesting user.</returns>
    internal async Task<string> SubmitAsync(ulong guild, ulong actor, ulong id, string name, string action, string command, string branch = "")
    {
        var target = Resolve(guild, actor, name, action);
        if (target is null)
            return "This operation is unavailable to you here.";
        if (action == "console" ? !ValidCommand(command) : command.Length != 0)
            return "Supply one console line of at most 512 UTF-8 bytes without control characters.";
        if (branch.Length != 0 && (action is not ("create" or "update") || !GameProtocol.ValidBranch(branch)))
            return "Choose an approved branch from /server branches.";

        if (!await _connections.WaitAsync(0))
            return "Too many game host requests are in progress. Try again shortly.";

        try
        {
            string packet = GameProtocol.Encode(guild, actor, id, name, action, command, branch);
            return await GameConnection.SendAsync(target, packet);
        }
        finally
        {
            _connections.Release();
        }
    }

    /// <summary>Loads the optional inventory from an administrator-controlled file.</summary>
    /// <returns>The configured instances or an empty array when the module is disabled.</returns>
    private static GameTarget[] Load()
    {
        string? path = Environment.GetEnvironmentVariable("BAROBOT_GAME_HOSTS_FILE");
        if (string.IsNullOrWhiteSpace(path))
            return [];

        var options = new JsonSerializerOptions { UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow };
        return JsonSerializer.Deserialize<GameTarget[]>(File.ReadAllBytes(path), options)
            ?? throw new InvalidDataException("Expected a game host array.");
    }

    /// <summary>Validates the local policy, numeric private IP address and dedicated key paths.</summary>
    /// <param name="target">The game instance to inspect.</param>
    /// <returns>True when the instance has an unambiguous destination and a valid access policy.</returns>
    private static bool Valid(GameTarget target)
    {
        static bool SafePath(string? path) =>
            path is not null && Path.IsPathFullyQualified(path) && Regex.IsMatch(path, @"\A[A-Za-z0-9_./:\\-]+\z");

        if (target.GuildId == 0 || target.Name is null || !Regex.IsMatch(target.Name, @"\A[a-z][a-z0-9-]{0,19}\z") ||
            target.Port is < 1 or > 65535 || !SafePath(target.KeyPath) || !SafePath(target.KnownHostsPath) ||
            target.Operators is not { Length: > 0 } || target.Operators.Contains(0UL) ||
            target.ConsoleUsers is null || target.ConsoleUsers.Except(target.Operators).Any() ||
            !IPAddress.TryParse(target.Address, out var ip) || ip.ToString() != target.Address)
            return false;

        return ip.GetAddressBytes() is [10, _, _, _] or [172, >= 16 and <= 31, _, _] or [192, 168, _, _] or [100, >= 64 and <= 127, _, _];
    }
}
