// -----------------------------------------------------------------------
// <copyright file="PingCommand.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Commands;

using Discord.Interactions;

/// <summary>
/// Contains the ping command.
/// </summary>
public class PingCommand : InteractionModuleBase<SocketInteractionContext>
{
    /// <summary>
    /// Handles execution of the ping command.
    /// </summary>
    /// <returns>>A <see cref="Task"/> representing the asynchronous operation.</returns>
    [SlashCommand("ping", "Replies with the latency of the bot")]
    public async Task Execute() => await RespondAsync($"Pong! {Context.Client.Latency}ms");
}