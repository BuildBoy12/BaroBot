// -----------------------------------------------------------------------
// <copyright file="GuildPolicy.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Services;

using Discord;
using Discord.WebSocket;

/// <summary>Holds validated, process-wide defaults and explicit Discord ID lists for each guild.</summary>
public sealed class GuildPolicy
{
    private readonly HashSet<ulong> _managed = ReadIds("BAROBOT_MANAGED_RENTAL_GUILDS");
    private readonly HashSet<ulong> _channels = ReadIds("BAROBOT_LOG_EXCLUDED_CHANNELS");
    private readonly HashSet<ulong> _categories = ReadIds("BAROBOT_LOG_EXCLUDED_CATEGORIES");

    /// <summary>Gets the minimum time between room creations by the same member in a guild.</summary>
    internal TimeSpan Cooldown { get; } = TimeSpan.FromSeconds(ReadNumber("BAROBOT_RENT_COOLDOWN_SECONDS", 30, 3600));

    /// <summary>Gets the grace period before removing data for a confirmed guild departure.</summary>
    internal TimeSpan Retention { get; } = TimeSpan.FromDays(ReadNumber("BAROBOT_GUILD_RETENTION_DAYS", 30, 3650));

    /// <summary>Tests log eligibility before reading message content and again before delivery.</summary>
    /// <param name="isPublic">Whether everyone can read the channel history.</param>
    /// <param name="excluded">Whether the source channel is excluded.</param>
    /// <param name="parentExcluded">Whether the enclosing category is excluded.</param>
    /// <returns>True only for public sources outside all exclusions.</returns>
    internal static bool AllowsLog(bool isPublic, bool excluded, bool parentExcluded) =>
        isPublic && !excluded && !parentExcluded;

    /// <summary>Checks visibility grants and denials for the default role and other recipients.</summary>
    /// <param name="channel">The source channel.</param>
    /// <returns>True when the default role can read history and no other overwrite denies access.</returns>
    internal static bool PublicHistory(SocketTextChannel channel)
    {
        var everyone = channel.Guild.EveryoneRole;
        var overwrite = channel.GetPermissionOverwrite(everyone);
        return Resolve(overwrite?.ViewChannel, everyone.Permissions.ViewChannel) &&
               Resolve(overwrite?.ReadMessageHistory, everyone.Permissions.ReadMessageHistory) &&
               !channel.PermissionOverwrites.Any(rule =>
                   rule.TargetId != everyone.Id &&
                   (rule.Permissions.ViewChannel == PermValue.Deny ||
                    rule.Permissions.ReadMessageHistory == PermValue.Deny));
    }

    /// <summary>Builds a renter overwrite without changing inherited management rights by default.</summary>
    /// <param name="managed">Whether this guild explicitly grants room management.</param>
    /// <returns>The overwrite assigned to the renter in the newly created room.</returns>
    internal static OverwritePermissions RenterPermissions(bool managed) =>
        new(
            viewChannel: PermValue.Allow,
            manageChannel: managed ? PermValue.Allow : PermValue.Inherit,
            connect: PermValue.Allow,
            speak: PermValue.Allow,
            moveMembers: managed ? PermValue.Allow : PermValue.Inherit,
            stream: PermValue.Allow);

    /// <summary>Checks that a guild source is an eligible public text or announcement channel.</summary>
    /// <param name="source">The channel that produced the gateway event.</param>
    /// <returns>True when the channel and its parent permit logging.</returns>
    internal bool CanLog(SocketGuildChannel? source) =>
        source is SocketTextChannel text && text.GetChannelType() is ChannelType.Text or ChannelType.News &&
        AllowsLog(PublicHistory(text), _channels.Contains(text.Id), text.CategoryId is ulong id && _categories.Contains(id));

    /// <summary>Returns the configured room permissions for a guild.</summary>
    /// <param name="guildId">The server in which the room will be created.</param>
    /// <returns>The renter’s channel-specific overwrite.</returns>
    internal OverwritePermissions ForGuild(ulong guildId) => RenterPermissions(_managed.Contains(guildId));

    /// <summary>Applies the channel overwrite to the inherited permission.</summary>
    /// <param name="value">The explicit override, if present.</param>
    /// <param name="inherited">The default permission.</param>
    /// <returns>The effective permission for the default role.</returns>
    private static bool Resolve(PermValue? value, bool inherited) => value switch
    {
        PermValue.Allow => true,
        PermValue.Deny => false,
        _ => inherited,
    };

    /// <summary>Reads a list of positive Discord snowflakes and rejects invalid settings at startup.</summary>
    /// <param name="name">The environment variable to parse.</param>
    /// <returns>The configured IDs, or an empty set when unset.</returns>
    private static HashSet<ulong> ReadIds(string name)
    {
        HashSet<ulong> ids = new();
        string? raw = Environment.GetEnvironmentVariable(name);
        if (string.IsNullOrWhiteSpace(raw))
            return ids;

        foreach (string part in raw.Split(',', StringSplitOptions.TrimEntries))
        {
            if (!ulong.TryParse(part, out ulong id) || id == 0)
                throw new InvalidOperationException($"Invalid Discord ID in {name}.");

            ids.Add(id);
        }

        return ids;
    }

    /// <summary>Reads a positive, bounded integer setting.</summary>
    /// <param name="name">The variable to read.</param>
    /// <param name="fallback">The default when the variable is absent.</param>
    /// <param name="maximum">The largest supported value.</param>
    /// <returns>The validated value or the default.</returns>
    private static int ReadNumber(string name, int fallback, int maximum)
    {
        string? raw = Environment.GetEnvironmentVariable(name);
        if (string.IsNullOrWhiteSpace(raw))
            return fallback;

        return int.TryParse(raw, out int value) && value > 0 && value <= maximum
            ? value
            : throw new InvalidOperationException($"{name} must be between 1 and {maximum}.");
    }
}
