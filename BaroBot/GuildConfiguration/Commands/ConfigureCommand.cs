// -----------------------------------------------------------------------
// <copyright file="ConfigureCommand.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.GuildConfiguration.Commands;

using BaroBot.Database;
using BaroBot.Database.Collections;
using Discord.Interactions;

/// <summary>
/// Contains commands relating to the configuration of a specific guilds preferences.
/// </summary>
[EnabledInDm(false)]
[Group("configure", "Commands related to configuring a guilds preferences")]
public partial class ConfigureCommand : InteractionModuleBase<SocketInteractionContext>
{
    private readonly GuildConfigurationCollection configCollection;

    /// <summary>
    /// Initializes a new instance of the <see cref="ConfigureCommand"/> class.
    /// </summary>
    /// <param name="database">An instance of the <see cref="Database"/> collection.</param>
    public ConfigureCommand(Database database)
    {
        configCollection = database.GetCollection<GuildConfigurationCollection>();
    }
}