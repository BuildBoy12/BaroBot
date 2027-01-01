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
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

/// <summary>
/// Handles the installation of slash commands.
/// </summary>
public sealed class SlashCommandService : IHostedService
{
    private readonly IServiceProvider _services;
    private readonly InteractionService _interactionService;
    private readonly DiscordSocketClient _client;
    private readonly ILogger<SlashCommandService> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="SlashCommandService"/> class.
    /// </summary>
    /// <param name="services">The provider for dependency injection.</param>
    /// <param name="interactionService">An instance of the <see cref="InteractionService"/> class.</param>
    /// <param name="client">An instance of the <see cref="DiscordSocketClient"/> class.</param>
    /// <param name="logger">The host logger for structured operational events.</param>
    public SlashCommandService(
        IServiceProvider services,
        InteractionService interactionService,
        DiscordSocketClient client,
        ILogger<SlashCommandService> logger)
    {
        _logger = logger;
        _services = services;
        _interactionService = interactionService;
        _client = client;
    }

    /// <summary>
    /// Registers type converters, loads interaction modules and subscribes to command events.
    /// </summary>
    /// <param name="cancellationToken">The token supplied by the host for startup.</param>
    /// <returns>A task that completes when the service has initialized.</returns>
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        foreach (KeyValuePair<Type, TypeConverter> typeConverter in GetTypeConverters())
            _interactionService.AddTypeConverter(typeConverter.Key, typeConverter.Value);

        IEnumerable<ModuleInfo> registeredModules = await _interactionService.AddModulesAsync(Assembly.GetExecutingAssembly(), _services);
        _logger.LogInformation("Registered {ModuleCount} interaction modules", registeredModules.Count());

        _client.InteractionCreated += HandleInteraction;
        _interactionService.SlashCommandExecuted += HandleSlashCommand;
        _interactionService.ContextCommandExecuted += HandleContextCommand;
        _interactionService.ComponentCommandExecuted += HandleComponentCommand;

        _logger.LogInformation("Started Slash Command Service");
    }

    /// <summary>
    /// Detaches the interaction and command result handlers.
    /// </summary>
    /// <param name="cancellationToken">The token supplied by the host for shutdown.</param>
    /// <returns>A task that represents the shutdown operation.</returns>
    public Task StopAsync(CancellationToken cancellationToken)
    {
        _client.InteractionCreated -= HandleInteraction;
        _interactionService.SlashCommandExecuted -= HandleSlashCommand;
        _interactionService.ContextCommandExecuted -= HandleContextCommand;
        _interactionService.ComponentCommandExecuted -= HandleComponentCommand;

        _logger.LogInformation("Stopped Slash Command Service");
        return Task.CompletedTask;
    }

    /// <summary>
    /// Discovers concrete interaction converters in the running assembly.
    /// </summary>
    /// <returns>A dictionary mapping each supported parameter type to its converter.</returns>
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

    /// <summary>
    /// Attempts to notify the caller privately about a command failure.
    /// </summary>
    /// <param name="context">The interaction whose response or follow-up should carry the error.</param>
    /// <returns>A task that completes after the notification attempt.</returns>
    private async Task ReportAsync(IInteractionContext context)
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
            _logger.LogWarning(
                LogDiagnostics.Sanitize(e),
                "Could not respond to interaction {InteractionId}: {ErrorType}",
                context.Interaction.Id,
                e.GetType().Name);
        }
    }

    /// <summary>
    /// Logs a failed interaction and reports it to the caller unless the command is unknown.
    /// </summary>
    /// <param name="context">The interaction that produced the result.</param>
    /// <param name="result">The execution result returned by Discord.Net.</param>
    /// <returns>A task that completes after processing the result.</returns>
    private async Task HandleServiceError(IInteractionContext context, IResult result)
    {
        if (result.IsSuccess || result.Error == InteractionCommandError.UnknownCommand)
            return;

        _logger.LogError("Interaction {InteractionId} failed ({Result}).", context.Interaction.Id, result.Error);
        await ReportAsync(context);
    }

    /// <summary>
    /// Executes an incoming interaction and reports unexpected application command errors.
    /// </summary>
    /// <param name="interaction">The interaction received from Discord.</param>
    /// <returns>A task that completes when dispatch or error handling finishes.</returns>
    private async Task HandleInteraction(SocketInteraction interaction)
    {
        SocketInteractionContext context = new(_client, interaction);
        try
        {
            await _interactionService.ExecuteCommandAsync(context, _services);
        }
        catch (Exception e)
        {
            _logger.LogError(
                LogDiagnostics.Sanitize(e),
                "Interaction {InteractionId} threw {ErrorType}.",
                interaction.Id,
                e.GetType().Name);
            if (interaction.Type == InteractionType.ApplicationCommand)
                await ReportAsync(context);
        }
    }

    /// <summary>
    /// Checks the result of a slash command for errors.
    /// </summary>
    /// <param name="info">The registered slash command metadata.</param>
    /// <param name="context">The context in which the interaction ran.</param>
    /// <param name="result">The execution result returned by Discord.Net.</param>
    /// <returns>A task that completes after any failure has been reported.</returns>
    private async Task HandleSlashCommand(SlashCommandInfo info, IInteractionContext context, IResult result)
        => await HandleServiceError(context, result);

    /// <summary>
    /// Checks the result of a context menu command for errors.
    /// </summary>
    /// <param name="info">The registered context menu command metadata.</param>
    /// <param name="context">The context in which the interaction ran.</param>
    /// <param name="result">The execution result returned by Discord.Net.</param>
    /// <returns>A task that completes after any failure has been reported.</returns>
    private async Task HandleContextCommand(ContextCommandInfo info, IInteractionContext context, IResult result)
        => await HandleServiceError(context, result);

    /// <summary>
    /// Checks the result of a component interaction for errors.
    /// </summary>
    /// <param name="info">The registered component interaction metadata.</param>
    /// <param name="context">The context in which the interaction ran.</param>
    /// <param name="result">The execution result returned by Discord.Net.</param>
    /// <returns>A task that completes after any failure has been reported.</returns>
    private async Task HandleComponentCommand(ComponentCommandInfo info, IInteractionContext context, IResult result)
        => await HandleServiceError(context, result);
}
