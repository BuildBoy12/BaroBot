// -----------------------------------------------------------------------
// <copyright file="MessageLoggingService.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Services;

using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Threading.Channels;
using BaroBot.API;
using BaroBot.Database.Domain;
using Discord;
using Discord.WebSocket;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

/// <summary>
/// Logs only to a configured, private, bot-writable destination.
/// </summary>
/// <param name="database">An instance of the <see cref="DatabaseService"/> class.</param>
/// <param name="discord">An instance of the <see cref="DiscordSocketClient"/> class.</param>
/// <param name="policy">The source channel and category exclusions.</param>
/// <param name="logger">The host logger for structured operational events.</param>
public sealed class MessageLoggingService(
    DatabaseService database,
    DiscordSocketClient discord,
    GuildPolicy policy,
    ILogger<MessageLoggingService> logger) : BackgroundService
{
    private static readonly Meter Meter = new("BaroBot.MessageLogging");
    private static readonly Histogram<double> Latency = Meter.CreateHistogram<double>("barobot.log.duration", "ms");
    private static readonly Counter<long> Dropped = Meter.CreateCounter<long>("barobot.log.dropped");
    private static readonly Counter<long> Failures = Meter.CreateCounter<long>("barobot.log.failed");
    private readonly Channel<LogItem> _queue = Channel.CreateBounded<LogItem>(new BoundedChannelOptions(512)
    {
        SingleReader = true,
        FullMode = BoundedChannelFullMode.Wait,
    });

    private long _lost;

    /// <summary>
    /// Starts the delivery worker and subscribes to message edits and deletions.
    /// </summary>
    /// <param name="cancellationToken">The token supplied by the host for startup.</param>
    /// <returns>A task that completes when the service has initialized.</returns>
    public override async Task StartAsync(CancellationToken cancellationToken)
    {
        await base.StartAsync(cancellationToken);
        discord.MessageDeleted += OnMessageDeleted;
        discord.MessageUpdated += OnMessageUpdated;
    }

    /// <summary>
    /// Unsubscribes from message events and closes the moderation log queue.
    /// </summary>
    /// <param name="cancellationToken">The token supplied by the host for shutdown.</param>
    /// <returns>A task that represents the shutdown operation.</returns>
    public override Task StopAsync(CancellationToken cancellationToken)
    {
        discord.MessageDeleted -= OnMessageDeleted;
        discord.MessageUpdated -= OnMessageUpdated;
        _queue.Writer.TryComplete();
        return base.StopAsync(cancellationToken);
    }

    /// <summary>
    /// Truncates a string to fit within Discord's embed description length limit while preserving UTF-16 surrogate pairs.
    /// </summary>
    /// <param name="value">The string to fit within the embed description length limit.</param>
    /// <returns>
    /// The original string if its length does not exceed 4096 UTF-16 code units,
    /// or a truncated string ending with an ellipsis otherwise.
    /// </returns>
    internal static string Fit(string value)
    {
        if (value.Length <= 4096)
            return value;

        int length = char.IsHighSurrogate(value[4094]) ? 4094 : 4095;
        return value[..length] + "…";
    }

    /// <summary>
    /// Determines whether a text channel satisfies the privacy and permission requirements for message logging.
    /// </summary>
    /// <param name="channel">The text channel to evaluate as a potential logging destination.</param>
    /// <returns>
    /// <see langword="true"/> if the channel explicitly denies visibility to <c>@everyone</c>,
    /// restricts explicit visibility grants to the bot, administrators, and server managers,
    /// and permits the bot to view the channel, send messages, and embed links,
    /// or <see langword="false"/> otherwise.
    /// </returns>
    internal static bool ValidDestination(SocketTextChannel channel)
    {
        if (channel.GetChannelType() != ChannelType.Text ||
            channel.GetPermissionOverwrite(channel.Guild.EveryoneRole)?.ViewChannel != PermValue.Deny)
            return false;

        // An everyone deny alone still permits a broad member-role allow.
        foreach (var rule in channel.PermissionOverwrites)
        {
            if (rule.Permissions.ViewChannel != PermValue.Allow || rule.TargetId == channel.Guild.CurrentUser.Id)
                continue;

            GuildPermissions? recipient = rule.TargetType == PermissionTarget.Role
                ? channel.Guild.GetRole(rule.TargetId)?.Permissions
                : channel.Guild.GetUser(rule.TargetId)?.GuildPermissions;
            if (recipient is not { } grants || !(grants.Administrator || grants.ManageGuild))
                return false;
        }

        var permissions = channel.Guild.CurrentUser.GetPermissions(channel);
        return permissions is { ViewChannel: true, SendMessages: true, EmbedLinks: true };
    }

    /// <summary>
    /// Delivers queued moderation entries and records delivery failures.
    /// </summary>
    /// <param name="stoppingToken">The token signaled when the host requests shutdown.</param>
    /// <returns>A task that represents the lifetime of the background service.</returns>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var item in _queue.Reader.ReadAllAsync(stoppingToken))
        {
            Observe("queue", item.Enqueued);
            try
            {
                await SendAsync(item, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception error)
            {
                Failures.Add(1);
                logger.LogError(
                    LogDiagnostics.Sanitize(error),
                    "Log delivery failed in guild {GuildId} ({ErrorType}).",
                    item.GuildId,
                    error.GetType().Name);
            }
        }
    }

    /// <summary>
    /// Records elapsed time for a delivery stage and reports slow database or Discord calls.
    /// </summary>
    /// <param name="stage">The queue, database or Discord stage to measure.</param>
    /// <param name="started">The timestamp captured by <see cref="Stopwatch.GetTimestamp"/> at the start of the stage.</param>
    private void Observe(string stage, long started)
    {
        double elapsed = Stopwatch.GetElapsedTime(started).TotalMilliseconds;
        Latency.Record(elapsed, new KeyValuePair<string, object?>("stage", stage));
        if (elapsed >= 1000 && stage != "queue")
            logger.LogWarning("Slow moderation log {Stage} operation ({Milliseconds:F0} ms).", stage, elapsed);
    }

    /// <summary>
    /// Queues a moderation entry for a deletion in a cached guild channel.
    /// </summary>
    /// <param name="message">The deleted message reference, including its cached content when available.</param>
    /// <param name="channel">The channel where the message was deleted.</param>
    /// <returns>A completed task after the event is queued, dropped or ignored.</returns>
    private Task OnMessageDeleted(Cacheable<IMessage, ulong> message, Cacheable<IMessageChannel, ulong> channel)
    {
        if (!channel.HasValue || channel.Value is not SocketGuildChannel source || !policy.CanLog(source))
            return Task.CompletedTask;

        string body = message.HasValue && message.Value is { } old
            ? $"Author {old.Author.Mention}\n{old.Content}"
            : $"Message {message.Id} was outside the socket cache.";
        return Enqueue(source, "Message deleted", body, Color.DarkOrange);
    }

    /// <summary>
    /// Queues changed message content or a link when the original content is unavailable.
    /// </summary>
    /// <param name="before">The message before the update, if cached.</param>
    /// <param name="after">The current message.</param>
    /// <param name="channel">The channel containing the message.</param>
    /// <returns>A completed task after the event is queued, dropped or ignored.</returns>
    private Task OnMessageUpdated(Cacheable<IMessage, ulong> before, SocketMessage after, ISocketMessageChannel channel)
    {
        if (channel is not SocketGuildChannel source || !policy.CanLog(source))
            return Task.CompletedTask;
        if (!before.HasValue || before.Value is not { } old)
            return Enqueue(source, "Message updated", $"No earlier content cached. {after.GetJumpUrl()}", Color.Orange);
        if (old.Content == after.Content)
            return Task.CompletedTask;

        var (previous, current) = StringDiff.Formatted(old.Content.Strip(), after.Content.Strip());
        return Enqueue(source, "Message edited", $"{after.Author.Mention} · [Original post]({after.GetJumpUrl()})\nBefore\n{previous}\nAfter\n{current}", Color.Orange);
    }

    /// <summary>
    /// Attempts to queue a moderation entry without blocking the gateway and counts rejected entries.
    /// </summary>
    /// <param name="source">The channel where the event occurred.</param>
    /// <param name="title">The embed title.</param>
    /// <param name="body">The description to truncate to the Discord limit.</param>
    /// <param name="color">The embed accent color.</param>
    /// <returns>A completed task that does not wait for delivery.</returns>
    private Task Enqueue(SocketGuildChannel source, string title, string body, Color color)
    {
        if (!_queue.Writer.TryWrite(new LogItem(source.Guild.Id, source.Id, title, Fit(body), color, Stopwatch.GetTimestamp())))
        {
            Dropped.Add(1);
            long lost = Interlocked.Increment(ref _lost);
            if (lost == 1 || lost % 100 == 0)
                logger.LogWarning("Moderation log queue full or closed. Dropped {Lost} events since startup.", lost);
        }

        return Task.CompletedTask;
    }

    /// <summary>
    /// Loads the configured destination and rechecks its permissions before sending the moderation embed.
    /// </summary>
    /// <param name="item">The queued entry to deliver.</param>
    /// <param name="token">The token that cancels the operation.</param>
    /// <returns>A task that completes after delivery or after skipping an unsuitable destination.</returns>
    private async Task SendAsync(LogItem item, CancellationToken token)
    {
        long started = Stopwatch.GetTimestamp();
        GuildConfig? config;
        try
        {
            config = await database.FetchOneAsync<GuildConfig>(c => c.GuildId == item.GuildId);
        }
        finally
        {
            Observe("database", started);
        }

        token.ThrowIfCancellationRequested();
        if (config is null || config.LogChannelId == 0 || config.LogChannelId == item.SourceId ||
            discord.GetGuild(item.GuildId) is not { } guild || !((IGuild)guild).Available ||
            !policy.CanLog(guild.GetChannel(item.SourceId)) ||
            guild.GetTextChannel(config.LogChannelId) is not { } target || !ValidDestination(target))
            return;

        var embed = new EmbedBuilder().WithTitle(item.Title)
            .WithDescription(Fit($"<#{item.SourceId}>\n{item.Body}")).WithColor(item.Color).WithCurrentTimestamp().Build();
        started = Stopwatch.GetTimestamp();
        try
        {
            await target.SendMessageAsync(
                embed: embed,
                allowedMentions: AllowedMentions.None,
                options: new RequestOptions { CancelToken = token });
        }
        finally
        {
            Observe("discord", started);
        }
    }

    /// <summary>
    /// Carries a moderation event from the gateway to the delivery worker.
    /// </summary>
    /// <param name="GuildId">The ID of the guild that owns the channel.</param>
    /// <param name="SourceId">The ID of the channel where the event occurred.</param>
    /// <param name="Title">The embed title.</param>
    /// <param name="Body">The bounded description for the log entry.</param>
    /// <param name="Color">The embed accent color.</param>
    /// <param name="Enqueued">The timestamp used to measure queue latency.</param>
    private sealed record LogItem(ulong GuildId, ulong SourceId, string Title, string Body, Color Color, long Enqueued);
}
