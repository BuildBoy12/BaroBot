// -----------------------------------------------------------------------
// <copyright file="SteamCommand.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Commands.SteamCommands;

using BaroBot.Services;
using Discord.Interactions;

/// <summary>Controls this member's Steam preferences in this guild.</summary>
[RequireContext(ContextType.Guild)]
[Group("steam", "Configure game roles for this server")]
public partial class SteamCommand : InteractionModuleBase<SocketInteractionContext>
{
    private static readonly HttpClient Client = new() { Timeout = TimeSpan.FromSeconds(12) };
    private readonly EnvironmentConfig _environmentConfig;
    private readonly SteamLinkService _steamLinkService;

    /// <summary>
    /// Initializes a new instance of the <see cref="SteamCommand"/> class.
    /// </summary>
    /// <param name="environmentConfig">An instance of the <see cref="EnvironmentConfig"/>.</param>
    /// <param name="steamLinkService">An instance of the <see cref="SteamLinkService"/>.</param>
    public SteamCommand(EnvironmentConfig environmentConfig, SteamLinkService steamLinkService)
    {
        _environmentConfig = environmentConfig;
        _steamLinkService = steamLinkService;
    }
}
