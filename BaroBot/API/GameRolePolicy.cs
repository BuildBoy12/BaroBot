// -----------------------------------------------------------------------
// <copyright file="GameRolePolicy.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.API;

using BaroBot.Database.Domain;
using Discord;
using Discord.WebSocket;

/// <summary>One decision for listing, toggling and both Steam grant paths.</summary>
internal static class GameRolePolicy
{
    private static readonly ulong ViewOnly = new OverwritePermissions(viewChannel: PermValue.Allow).AllowValue;

    /// <summary>
    /// Resolves the role associated with a category for self-assignment or Steam synchronization.
    /// </summary>
    /// <param name="guild">The guild in which to resolve the role.</param>
    /// <param name="category">The category associated with the role.</param>
    /// <returns>
    /// The associated <see cref="SocketRole"/> if the category permits self-assignment and the role
    /// satisfies the required permission and hierarchy checks, or <see langword="null"/> otherwise.
    /// </returns>
    internal static SocketRole? Resolve(SocketGuild guild, Category category) =>
        DedicatedRole(guild, category, category.SelfAssignable);

    /// <summary>
    /// Resolves the role associated with a bot-owned category for administrative operations.
    /// </summary>
    /// <param name="guild">The guild in which to resolve the role.</param>
    /// <param name="category">The category associated with the role.</param>
    /// <returns>
    /// The associated <see cref="SocketRole"/> if the category is owned by the bot and the role
    /// satisfies the required permission and hierarchy checks, or <see langword="null"/> otherwise.
    /// </returns>
    internal static SocketRole? ResolveOwned(SocketGuild guild, Category category) =>
        DedicatedRole(guild, category, category.BotOwned);

    /// <summary>
    /// Determines whether a user can manage the channel.
    /// </summary>
    /// <param name="caller">The user attempting the operation.</param>
    /// <param name="channel">The channel the user is attempting to manage.</param>
    /// <returns>A value indicating whether a user can manage the channel.</returns>
    internal static bool CanManageChannel(SocketGuildUser caller, SocketGuildChannel channel)
    {
        static bool Allowed(SocketGuildUser member, SocketGuildChannel target)
        {
            var permissions = member.GetPermissions(target);
            return permissions is { ViewChannel: true, ManageChannel: true, ManageRoles: true };
        }

        return caller.Guild.Id == channel.Guild.Id && Allowed(caller, channel) &&
               Allowed(channel.Guild.CurrentUser, channel);
    }

    /// <summary>
    /// Determines whether a role satisfies the guild-level requirements for the requested operation.
    /// </summary>
    /// <param name="approved">Whether the role is approved for the requested operation.</param>
    /// <param name="everyone">Whether the role is the guild's <c>@everyone</c> role.</param>
    /// <param name="managed">Whether the role is managed by an integration.</param>
    /// <param name="granted">The raw bitmask of guild-level permissions granted by the role.</param>
    /// <param name="position">The position of the role in the guild's role hierarchy.</param>
    /// <param name="botPosition">The position of the bot's highest role in the guild's role hierarchy.</param>
    /// <returns>
    /// <see langword="true"/> if the role is approved, is neither the <c>@everyone</c> role nor managed by an
    /// integration, grants no guild-level permissions, and is below the bot's highest role;
    /// otherwise, <see langword="false"/>.
    /// </returns>
    internal static bool SafeRole(bool approved, bool everyone, bool managed, ulong granted, int position, int botPosition) =>
        approved && !everyone && !managed && granted == 0 && position < botPosition;

    /// <summary>
    /// Determines whether the caller can manage the role in the guild.
    /// </summary>
    /// <param name="guild">The guild the user is in.</param>
    /// <param name="caller">The user that is performing the operation.</param>
    /// <param name="role">The role the user is attempting to manage.</param>
    /// <returns>A value indicating whether the caller can manage the role in the guild.</returns>
    internal static bool CanManage(SocketGuild guild, SocketGuildUser caller, SocketRole role) =>
        role.Guild.Id == guild.Id && caller.Guild.Id == guild.Id && role is { IsManaged: false, IsEveryone: false } &&
        role.Position < guild.CurrentUser.Hierarchy && guild.CurrentUser.GuildPermissions.ManageRoles &&
        (caller.Id == guild.OwnerId || role.Position < caller.Hierarchy);

    private static SocketRole? DedicatedRole(SocketGuild guild, Category category, bool approved)
    {
        if (category.GuildId != guild.Id || !((IGuild)guild).Available ||
            guild.GetCategoryChannel(category.CategoryId) is null ||
            guild.GetRole(category.RoleId) is not { } role ||
            !guild.CurrentUser.GuildPermissions.ManageRoles ||
            !SafeRole(approved, role.IsEveryone, role.IsManaged, role.Permissions.RawValue, role.Position, guild.CurrentUser.Hierarchy))
            return null;

        // An approved role may open only its game category and the channels beneath it.
        foreach (var channel in guild.Channels)
        {
            var allow = channel.GetPermissionOverwrite(role)?.AllowValue ?? 0UL;
            if (allow == 0)
                continue;

            bool inCategory = channel.Id == category.CategoryId ||
                (channel is SocketTextChannel text && text.CategoryId == category.CategoryId);
            if (!inCategory || (allow & ~ViewOnly) != 0)
                return null;
        }

        return role;
    }
}
