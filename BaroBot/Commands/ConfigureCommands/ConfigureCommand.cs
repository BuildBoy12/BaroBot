// -----------------------------------------------------------------------
// <copyright file="ConfigureCommand.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Commands.ConfigureCommands;

using BaroBot.Database.Collections;
using Discord.Interactions;

/// <summary>
/// Contains commands relating to the configuration of a specific guilds preferences.
/// </summary>
[EnabledInDm(false)]
[Group("configure", "Commands related to configuring a guilds preferences")]
public partial class ConfigureCommand : InteractionModuleBase<SocketInteractionContext>
{
    private readonly GuildConfigurationCollection configurationCollection;

    /// <summary>
    /// Initializes a new instance of the <see cref="ConfigureCommand"/> class.
    /// </summary>
    /// <param name="configurationCollection">An instance of the <see cref="GuildConfigurationCollection"/> collection.</param>
    public ConfigureCommand(GuildConfigurationCollection configurationCollection)
    {
        this.configurationCollection = configurationCollection;
    }
}