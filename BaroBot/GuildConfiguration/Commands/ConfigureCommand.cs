// -----------------------------------------------------------------------
// <copyright file="ConfigureCommand.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.GuildConfiguration.Commands;

using BaroBot.Services;
using Discord;
using Discord.Interactions;

/// <summary>
/// Contains commands relating to the configuration of a specific guilds preferences.
/// </summary>
[CommandContextType(InteractionContextType.Guild)]
[RequireContext(ContextType.Guild)]
[DefaultMemberPermissions(GuildPermission.ManageGuild)]
[RequireUserPermission(GuildPermission.ManageGuild)]
[Group("configure", "Commands related to configuring a guilds preferences")]
public partial class ConfigureCommand : InteractionModuleBase<SocketInteractionContext>
{
    private readonly DatabaseService database;

    /// <summary>
    /// Initializes a new instance of the <see cref="ConfigureCommand"/> class.
    /// </summary>
    /// <param name="database">The service that stores guild configuration changes.</param>
    public ConfigureCommand(DatabaseService database)
    {
        this.database = database;
    }
}
