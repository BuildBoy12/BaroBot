// -----------------------------------------------------------------------
// <copyright file="GameTarget.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.GameServerControl;

using System.Text.Json.Serialization;

/// <summary>Identifies one preconfigured game instance on a private host.</summary>
/// <param name="GuildId">The Discord guild that owns this instance.</param>
/// <param name="Name">The local server alias bound to the SSH key.</param>
/// <param name="Address">The private IPv4 address of the host.</param>
/// <param name="Port">The SSH port on the private interface.</param>
/// <param name="KeyPath">The absolute path to a dedicated private key.</param>
/// <param name="KnownHostsPath">The absolute path to verified server host keys.</param>
/// <param name="Operators">The Discord user IDs permitted to manage this instance.</param>
/// <param name="ConsoleUsers">The subset of operators allowed to write to the game console.</param>
internal sealed record GameTarget(
    [property: JsonRequired] ulong GuildId,
    [property: JsonRequired] string Name,
    [property: JsonRequired] string Address,
    [property: JsonRequired] int Port,
    [property: JsonRequired] string KeyPath,
    [property: JsonRequired] string KnownHostsPath,
    [property: JsonRequired] ulong[] Operators,
    [property: JsonRequired] ulong[] ConsoleUsers);
