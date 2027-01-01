// -----------------------------------------------------------------------
// <copyright file="DiscordLoggingService.cs" company="Build">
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

/// <summary>Forwards Discord gateway and interaction diagnostics to the host logging providers.</summary>
/// <param name="client">The gateway client whose log events are observed.</param>
/// <param name="interactions">The interaction service whose log events are observed.</param>
/// <param name="config">The configured credentials to suppress in both log sources.</param>
/// <param name="logger">The host logger that applies severity filters and formats events.</param>
internal sealed class DiscordLoggingService(
    DiscordSocketClient client,
    InteractionService interactions,
    EnvironmentConfig config,
    ILogger<DiscordLoggingService> logger) : IHostedService
{
    private readonly string?[] _credentials = [config.DiscordToken, config.SteamApiKey, config.DatabasePassword];

    /// <summary>Subscribes before modules are registered and the gateway connects.</summary>
    /// <param name="cancellationToken">Cancels startup before either handler is attached.</param>
    /// <returns>A completed task after both handlers have been attached.</returns>
    public Task StartAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        client.Log += OnGatewayLogAsync;
        interactions.Log += OnInteractionLogAsync;
        return Task.CompletedTask;
    }

    /// <summary>Detaches both handlers after the Discord services have stopped.</summary>
    /// <param name="cancellationToken">The host shutdown token. Detachment is synchronous.</param>
    /// <returns>A completed task after both handlers have been removed.</returns>
    public Task StopAsync(CancellationToken cancellationToken)
    {
        client.Log -= OnGatewayLogAsync;
        interactions.Log -= OnInteractionLogAsync;
        return Task.CompletedTask;
    }

    /// <summary>Maps Discord severity to host levels in descending order of importance.</summary>
    /// <param name="severity">The level reported by Discord.Net.</param>
    /// <returns>The equivalent host level, or warning for an unrecognized value.</returns>
    internal static LogLevel ToLogLevel(LogSeverity severity) => severity switch
    {
        LogSeverity.Critical => LogLevel.Critical,
        LogSeverity.Error => LogLevel.Error,
        LogSeverity.Warning => LogLevel.Warning,
        LogSeverity.Info => LogLevel.Information,
        LogSeverity.Verbose => LogLevel.Debug,
        LogSeverity.Debug => LogLevel.Trace,
        _ => LogLevel.Warning,
    };

    /// <summary>Limits diagnostics to short operational text without request paths, credentials or payloads.</summary>
    /// <param name="value">A Discord.Net source or message.</param>
    /// <param name="credentials">Sensitive configured values that must never be forwarded.</param>
    /// <returns>The original text when safe to display, otherwise a redaction marker.</returns>
    internal static string SafeText(string? value, params string?[] credentials)
    {
        if (string.IsNullOrWhiteSpace(value))
            return string.Empty;

        if (value.Length > 256 || value.Any(c => !char.IsAsciiLetterOrDigit(c) && !" .,:()-_".Contains(c)) ||
            credentials.Any(secret => !string.IsNullOrEmpty(secret) && value.Contains(secret, StringComparison.Ordinal)) ||
            value.Split(' ').Any(word => word.Length > 32) ||
            value.Contains("token", StringComparison.OrdinalIgnoreCase) ||
            value.Contains("authorization", StringComparison.OrdinalIgnoreCase) ||
            value.Contains("bearer", StringComparison.OrdinalIgnoreCase) ||
            value.Contains("password", StringComparison.OrdinalIgnoreCase) ||
            value.Contains("secret", StringComparison.OrdinalIgnoreCase) ||
            value.Contains("key", StringComparison.OrdinalIgnoreCase))
            return "[redacted]";

        return value;
    }

    /// <summary>Receives an event from the gateway client.</summary>
    /// <param name="message">The diagnostic emitted by Discord.Net.</param>
    /// <returns>A completed task once the event has been forwarded or filtered.</returns>
    private Task OnGatewayLogAsync(LogMessage message) => ForwardAsync("Gateway", message);

    /// <summary>Receives an event from the interaction service.</summary>
    /// <param name="message">The diagnostic emitted by the interaction framework.</param>
    /// <returns>A completed task once the event has been forwarded or filtered.</returns>
    private Task OnInteractionLogAsync(LogMessage message) => ForwardAsync("Interactions", message);

    /// <summary>Forwards a filtered event with its component, source and safe exception details.</summary>
    /// <param name="component">The service that raised the event.</param>
    /// <param name="message">The original Discord log event.</param>
    /// <returns>A completed task after processing the event.</returns>
    private Task ForwardAsync(string component, LogMessage message)
    {
        var level = ToLogLevel(message.Severity);
        if (logger.IsEnabled(level))
        {
            logger.Log(
                level,
                message.Exception is null ? null : LogDiagnostics.Sanitize(message.Exception),
                "Discord {Component} [{Source}] {Diagnostic}",
                component,
                SafeText(message.Source, _credentials),
                SafeText(message.Message, _credentials));
        }

        return Task.CompletedTask;
    }
}
