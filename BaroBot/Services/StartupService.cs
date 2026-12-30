// -----------------------------------------------------------------------
// <copyright file="StartupService.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Services;

using BaroBot.API;
using Discord;
using Discord.Interactions;
using Discord.WebSocket;
using Microsoft.Extensions.Hosting;

/// <summary>
/// Handles the startup of the bot.
/// </summary>
public sealed class StartupService : IHostedService
{
    private readonly DiscordSocketClient _discord;
    private readonly InteractionService _interactions;
    private readonly EnvironmentConfig _environmentConfig;

    /// <summary>
    /// Initializes a new instance of the <see cref="StartupService"/> class.
    /// </summary>
    /// <param name="discord">An instance of the <see cref="DiscordSocketClient"/> class.</param>
    /// <param name="environmentConfig">An instance of the <see cref="EnvironmentConfig"/>.</param>
    /// <param name="interactions">Modules already loaded by SlashCommandService.</param>
    public StartupService(DiscordSocketClient discord, EnvironmentConfig environmentConfig, InteractionService interactions)
    {
        _interactions = interactions;
        _discord = discord;
        _environmentConfig = environmentConfig;
    }

    /// <inheritdoc />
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
                await _interactions.RegisterCommandsGloballyAsync();
            else if (ulong.TryParse(staging, out ulong id) && _discord.GetGuild(id) is not null)
                await _interactions.RegisterCommandsToGuildAsync(id);
            else
                throw new InvalidOperationException("Invalid BAROBOT_TEST_GUILD_ID or unavailable staging guild.");

            Log.Info($"Ready as {_discord.CurrentUser.Username}.");
        }
        catch
        {
            try
            {
                await _discord.StopAsync();
            }
            catch (Exception error)
            {
                Log.Warn($"Shutdown after startup failure: {error.GetType().Name}");
            }

            throw;
        }
        finally
        {
            _discord.Ready -= OnReady;
        }
    }

    /// <inheritdoc />
    public async Task StopAsync(CancellationToken cancellationToken)
    {
        await _discord.StopAsync();
        await _discord.LogoutAsync();
    }
}
