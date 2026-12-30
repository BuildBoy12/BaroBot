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
using BaroBot.API;
using Discord;
using Discord.Interactions;
using Discord.WebSocket;
using Microsoft.Extensions.Hosting;

/// <summary>
/// Handles the installation of slash commands.
/// </summary>
public sealed class SlashCommandService : IHostedService
{
    private readonly IServiceProvider _services;
    private readonly InteractionService _interactionService;
    private readonly DiscordSocketClient _client;

    /// <summary>
    /// Initializes a new instance of the <see cref="SlashCommandService"/> class.
    /// </summary>
    /// <param name="services">The provider for dependency injection.</param>
    /// <param name="interactionService">An instance of the <see cref="InteractionService"/> class.</param>
    /// <param name="client">An instance of the <see cref="DiscordSocketClient"/> class.</param>
    public SlashCommandService(IServiceProvider services, InteractionService interactionService, DiscordSocketClient client)
    {
        _services = services;
        _interactionService = interactionService;
        _client = client;
    }

    /// <inheritdoc />
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        foreach (KeyValuePair<Type, TypeConverter> typeConverter in GetTypeConverters())
            _interactionService.AddTypeConverter(typeConverter.Key, typeConverter.Value);

        IEnumerable<ModuleInfo> registeredModules = await _interactionService.AddModulesAsync(Assembly.GetExecutingAssembly(), _services);
        Log.Info($"Registered {registeredModules.Count()} interaction modules");

        _client.InteractionCreated += HandleInteraction;
        _interactionService.SlashCommandExecuted += HandleSlashCommand;
        _interactionService.ContextCommandExecuted += HandleContextCommand;
        _interactionService.ComponentCommandExecuted += HandleComponentCommand;

        Log.Info("Started Slash Command Service");
    }

    /// <inheritdoc />
    public Task StopAsync(CancellationToken cancellationToken)
    {
        _client.InteractionCreated -= HandleInteraction;
        _interactionService.SlashCommandExecuted -= HandleSlashCommand;
        _interactionService.ContextCommandExecuted -= HandleContextCommand;
        _interactionService.ComponentCommandExecuted -= HandleComponentCommand;

        Log.Info("Stopped Slash Command Service");
        return Task.CompletedTask;
    }

    private static Dictionary<Type, TypeConverter> GetTypeConverters()
    {
        return Assembly.GetExecutingAssembly().GetTypes()
            .Where(type => type.IsClass && !type.IsAbstract && typeof(TypeConverter).IsAssignableFrom(type))
            .Select(type => new
            {
                Target = type.BaseType!.GetGenericArguments()[0],
                ClassInstance = (TypeConverter)Activator.CreateInstance(type)!,
            })
            .ToDictionary(t => t.Target, t => t.ClassInstance);
    }

    private static async Task ReportAsync(IInteractionContext context)
    {
        const string message = "I couldn't complete this command. Check permissions or try again later.";
        try
        {
            if (context.Interaction.HasResponded)
                await context.Interaction.FollowupAsync(message, ephemeral: true);
            else
                await context.Interaction.RespondAsync(message, ephemeral: true);
        }
        catch (Exception e)
        {
            Log.Warn($"Could not respond to interaction {context.Interaction.Id}: {e.GetType().Name}");
        }
    }

    private static async Task HandleServiceError(IInteractionContext context, IResult result)
    {
        if (result.IsSuccess || result.Error == InteractionCommandError.UnknownCommand)
            return;

        Log.Error($"Interaction {context.Interaction.Id} failed ({result.Error}).");
        await ReportAsync(context);
    }

    private async Task HandleInteraction(SocketInteraction interaction)
    {
        SocketInteractionContext context = new(_client, interaction);
        try
        {
            await _interactionService.ExecuteCommandAsync(context, _services);
        }
        catch (Exception e)
        {
            Log.Error($"Interaction {interaction.Id} threw {e.GetType().Name}.");
            if (interaction.Type == InteractionType.ApplicationCommand)
                await ReportAsync(context);
        }
    }

    private async Task HandleSlashCommand(SlashCommandInfo info, IInteractionContext context, IResult result)
        => await HandleServiceError(context, result);

    private async Task HandleContextCommand(ContextCommandInfo info, IInteractionContext context, IResult result)
        => await HandleServiceError(context, result);

    private async Task HandleComponentCommand(ComponentCommandInfo info, IInteractionContext context, IResult result)
        => await HandleServiceError(context, result);
}