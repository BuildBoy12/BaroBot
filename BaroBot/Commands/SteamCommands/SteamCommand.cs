// -----------------------------------------------------------------------
// <copyright file="SteamCommand.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Commands.SteamCommands;

using System.Text.Json;
using BaroBot.API;
using BaroBot.Services;
using Discord.Interactions;
using Discord.WebSocket;

/// <summary>
/// Contains commands related to managing steam integration.
/// </summary>
[RequireContext(ContextType.Guild)]
[Group("steam", "Commands related to steam integration")]
public partial class SteamCommand : InteractionModuleBase<SocketInteractionContext>
{
    private static readonly HttpClient Client = new();
    private readonly DatabaseService _database;
    private readonly DiscordSocketClient _client;
    private readonly EnvironmentConfig _environmentConfig;
    private readonly SteamLinkService _steamLinkService;

    /// <summary>
    /// Initializes a new instance of the <see cref="SteamCommand"/> class.
    /// </summary>
    /// <param name="database">An instance of the <see cref="DatabaseService"/> class.</param>
    /// <param name="client">An instance of the <see cref="DiscordSocketClient"/> class.</param>
    /// <param name="environmentConfig">An instance of the <see cref="EnvironmentConfig"/>.</param>
    /// <param name="steamLinkService">An instance of the <see cref="SteamLinkService"/>.</param>
    public SteamCommand(DatabaseService database, DiscordSocketClient client, EnvironmentConfig environmentConfig, SteamLinkService steamLinkService)
    {
        _database = database;
        _client = client;
        _environmentConfig = environmentConfig;
        _steamLinkService = steamLinkService;
    }
}