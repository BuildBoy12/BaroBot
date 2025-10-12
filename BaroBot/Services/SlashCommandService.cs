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
public class SlashCommandService : IHostedService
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
        _client.Connected += OnConnected;
        _interactionService.SlashCommandExecuted += HandleSlashCommand;
        _interactionService.ContextCommandExecuted += HandleContextCommand;
        _interactionService.ComponentCommandExecuted += HandleComponentCommand;

        Log.Info("Started Slash Command Service");
    }

    /// <inheritdoc />
    public Task StopAsync(CancellationToken cancellationToken)
    {
        _client.InteractionCreated -= HandleInteraction;
        _client.Connected -= OnConnected;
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

    private static async Task SafeRespondAsync(IInteractionContext context, string? text = null, Embed? embed = null, bool ephemeral = false)
    {
        if (context.Interaction.HasResponded)
            await context.Interaction.FollowupAsync(text: text, embed: embed, ephemeral: ephemeral);
        else
            await context.Interaction.RespondAsync(text: text, embed: embed, ephemeral: ephemeral);
    }

    private static async Task HandleServiceError(IInteractionContext context, IResult result)
    {
        if (result.IsSuccess || result.Error == InteractionCommandError.UnknownCommand)
            return;

        Log.Error(result.ErrorReason);
        await SafeRespondAsync(context, embed: new EmbedBuilder().WithTitle("Error").WithDescription(result.ErrorReason).WithColor(Color.Red).WithCurrentTimestamp().Build());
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
            Log.Error(nameof(HandleInteraction) + ": " + e);
            if (interaction.Type == InteractionType.ApplicationCommand)
                await SafeRespondAsync(context, embed: new EmbedBuilder().WithTitle("Error").WithDescription(e.Message).WithColor(Color.Red).WithCurrentTimestamp().Build());
        }
    }

    private async Task OnConnected()
    {
        await _interactionService.RegisterCommandsGloballyAsync();
        Log.Info($"Registered {_interactionService.SlashCommands.Count} slash commands");
    }

    private async Task HandleSlashCommand(SlashCommandInfo info, IInteractionContext context, IResult result)
        => await HandleServiceError(context, result);

    private async Task HandleContextCommand(ContextCommandInfo info, IInteractionContext context, IResult result)
        => await HandleServiceError(context, result);

    private async Task HandleComponentCommand(ComponentCommandInfo info, IInteractionContext context, IResult result)
        => await HandleServiceError(context, result);
}