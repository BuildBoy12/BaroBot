// -----------------------------------------------------------------------
// <copyright file="SlashCommandService.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Services;

using System;
using System.Reflection;
using System.Threading.Tasks;
using Discord;
using Discord.Interactions;
using Discord.WebSocket;

/// <summary>
/// Handles the installation of slash commands.
/// </summary>
public class SlashCommandService
{
    private readonly InteractionService interactionService;
    private readonly DiscordSocketClient client;

    /// <summary>
    /// Initializes a new instance of the <see cref="SlashCommandService"/> class.
    /// </summary>
    /// <param name="interactionService">An instance of the <see cref="InteractionService"/> class.</param>
    /// <param name="client">An instance of the <see cref="DiscordSocketClient"/> class.</param>
    public SlashCommandService(InteractionService interactionService, DiscordSocketClient client)
    {
        this.interactionService = interactionService;
        this.client = client;
    }

    /// <summary>
    /// Subscribes to all events required for slash commands.
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation.</returns>
    public async Task InstallCommandsAsync()
    {
        await interactionService.AddModulesAsync(Assembly.GetEntryAssembly(), null);
        client.InteractionCreated += HandleInteraction;
        interactionService.SlashCommandExecuted += HandleSlashCommand;
        interactionService.ContextCommandExecuted += HandleContextCommand;
        interactionService.ComponentCommandExecuted += HandleComponentCommand;
    }

    private async Task HandleInteraction(SocketInteraction interaction)
    {
        try
        {
            SocketInteractionContext context = new(client, interaction);
            await interactionService.ExecuteCommandAsync(context, null);
        }
        catch (Exception e)
        {
            Log.Error(nameof(HandleInteraction) + ": " + e);
            if (interaction.Type == InteractionType.ApplicationCommand)
                await interaction.RespondAsync(embed: new EmbedBuilder().WithTitle("Error").WithDescription(e.Message).WithColor(Color.Red).WithCurrentTimestamp().Build());
        }
    }

    private async Task HandleServiceError(IInteractionContext context, IResult result)
    {
        if (!result.IsSuccess && result.Error != InteractionCommandError.UnknownCommand)
        {
            Log.Error(result.ErrorReason);
            await context.Interaction.RespondAsync(embed: new EmbedBuilder().WithTitle("Error").WithDescription(result.ErrorReason).WithColor(Color.Red).WithCurrentTimestamp().Build());
        }
    }

    private async Task HandleSlashCommand(SlashCommandInfo info, IInteractionContext context, IResult result)
        => await HandleServiceError(context, result);

    private async Task HandleContextCommand(ContextCommandInfo info, IInteractionContext context, IResult result)
        => await HandleServiceError(context, result);

    private async Task HandleComponentCommand(ComponentCommandInfo info, IInteractionContext context, IResult result)
        => await HandleServiceError(context, result);
}