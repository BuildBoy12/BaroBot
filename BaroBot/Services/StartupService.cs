// -----------------------------------------------------------------------
// <copyright file="StartupService.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Services;

using Discord;
using Discord.Interactions;
using Discord.WebSocket;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

/// <summary>
/// Handles the startup of the bot.
/// </summary>
public sealed class StartupService : IHostedService
{
    private readonly DiscordSocketClient _discord;
    private readonly InteractionService _interactions;
    private readonly CommandCatalog _catalog;
    private readonly EnvironmentConfig _environmentConfig;
    private readonly ILogger<StartupService> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="StartupService"/> class.
    /// </summary>
    /// <param name="discord">An instance of the <see cref="DiscordSocketClient"/> class.</param>
    /// <param name="environmentConfig">An instance of the <see cref="EnvironmentConfig"/>.</param>
    /// <param name="interactions">Modules already loaded by SlashCommandService.</param>
    /// <param name="catalog">The commands returned by Discord for the active registration scope.</param>
    /// <param name="logger">The host logger for structured operational events.</param>
    public StartupService(
        DiscordSocketClient discord,
        EnvironmentConfig environmentConfig,
        InteractionService interactions,
        CommandCatalog catalog,
        ILogger<StartupService> logger)
    {
        _logger = logger;
        _catalog = catalog;
        _interactions = interactions;
        _discord = discord;
        _environmentConfig = environmentConfig;
    }

    /// <summary>
    /// Connects to Discord and publishes the commands registered globally or in the configured test guild.
    /// </summary>
    /// <param name="cancellationToken">The token supplied by the host for startup.</param>
    /// <returns>A task that completes when the service has initialized.</returns>
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        string? token = _environmentConfig.DiscordToken;
        if (string.IsNullOrWhiteSpace(token))
            throw new InvalidOperationException("Missing BAROBOT_DISCORD_TOKEN.");

        TokenUtils.ValidateToken(TokenType.Bot, token);
        var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Task OnReady()
        {
            ready.TrySetResult();
            return Task.CompletedTask;
        }

        _discord.Ready += OnReady;
        try
        {
            await _discord.LoginAsync(TokenType.Bot, token);
            await _discord.StartAsync();
            await ready.Task.WaitAsync(TimeSpan.FromSeconds(90), cancellationToken);

            // Run once after the gateway callback returns. A reconnect does not register again.
            string? staging = Environment.GetEnvironmentVariable("BAROBOT_TEST_GUILD_ID");
            if (staging is null)
                _catalog.Publish(null, (await _interactions.RegisterCommandsGloballyAsync()).Cast<IApplicationCommand>());
            else if (ulong.TryParse(staging, out ulong id) && _discord.GetGuild(id) is not null)
                _catalog.Publish(id, (await _interactions.RegisterCommandsToGuildAsync(id)).Cast<IApplicationCommand>());
            else
                throw new InvalidOperationException("Invalid BAROBOT_TEST_GUILD_ID or unavailable staging guild.");

            _logger.LogInformation("Ready as {BotName}.", _discord.CurrentUser.Username);
        }
        catch
        {
            try
            {
                await _discord.StopAsync();
            }
            catch (Exception error)
            {
                _logger.LogWarning(
                    LogDiagnostics.Sanitize(error),
                    "Shutdown after startup failure: {ErrorType}",
                    error.GetType().Name);
            }

            throw;
        }
        finally
        {
            _discord.Ready -= OnReady;
        }
    }

    /// <summary>
    /// Stops the Discord gateway and logs out the bot.
    /// </summary>
    /// <param name="cancellationToken">The token supplied by the host for shutdown.</param>
    /// <returns>A task that represents the shutdown operation.</returns>
    public async Task StopAsync(CancellationToken cancellationToken)
    {
        await _discord.StopAsync();
        await _discord.LogoutAsync();
    }
}
