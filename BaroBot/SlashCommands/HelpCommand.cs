// -----------------------------------------------------------------------
// <copyright file="HelpCommand.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.SlashCommands;

using System.Threading.Tasks;
using BaroBot.API;
using Discord.Interactions;

/// <inheritdoc />
public class HelpCommand : CategorizedCommandModule
{
    /// <inheritdoc />
    public override string Category { get; set; } = "Base";

    /// <summary>
    /// Lists all available commands.
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation.</returns>
    [SlashCommand("help", "Lists all available commands")]
    public async Task Execute()
    {
    }
}