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
    private readonly IServiceProvider services;
    private readonly InteractionService interactionService;
    private readonly DiscordSocketClient client;

    /// <summary>
    /// Initializes a new instance of the <see cref="SlashCommandService"/> class.
    /// </summary>
    /// <param name="services">The provider for dependency injection.</param>
    /// <param name="interactionService">An instance of the <see cref="InteractionService"/> class.</param>
    /// <param name="client">An instance of the <see cref="DiscordSocketClient"/> class.</param>
    public SlashCommandService(IServiceProvider services, InteractionService interactionService, DiscordSocketClient client)
    {
        this.services = services;
        this.interactionService = interactionService;
        this.client = client;
    }

    /// <inheritdoc />
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        foreach (KeyValuePair<Type, TypeConverter> typeConverter in GetTypeConverters())
            interactionService.AddTypeConverter(typeConverter.Key, typeConverter.Value);

        IEnumerable<ModuleInfo> registeredModules = await interactionService.AddModulesAsync(Assembly.GetExecutingAssembly(), services);
        Log.Info($"Registered {registeredModules.Count()} interaction modules");

        client.InteractionCreated += HandleInteraction;
        client.Connected += OnConnected;
        interactionService.SlashCommandExecuted += HandleSlashCommand;
        interactionService.ContextCommandExecuted += HandleContextCommand;
        interactionService.ComponentCommandExecuted += HandleComponentCommand;
    }

    /// <inheritdoc />
    public Task StopAsync(CancellationToken cancellationToken)
    {
        client.InteractionCreated += HandleInteraction;
        client.Connected += OnConnected;
        interactionService.SlashCommandExecuted += HandleSlashCommand;
        interactionService.ContextCommandExecuted += HandleContextCommand;
        interactionService.ComponentCommandExecuted += HandleComponentCommand;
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

    private async Task HandleInteraction(SocketInteraction interaction)
    {
        try
        {
            SocketInteractionContext context = new(client, interaction);
            await interactionService.ExecuteCommandAsync(context, services);
        }
        catch (Exception e)
        {
            Log.Error(nameof(HandleInteraction) + ": " + e);
            if (interaction.Type == InteractionType.ApplicationCommand)
                await interaction.RespondAsync(embed: new EmbedBuilder().WithTitle("Error").WithDescription(e.Message).WithColor(Color.Red).WithCurrentTimestamp().Build());
        }
    }

    private async Task OnConnected()
    {
        await interactionService.RegisterCommandsGloballyAsync();
        Log.Info($"Registered {interactionService.SlashCommands.Count} slash commands");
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