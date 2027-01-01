// -----------------------------------------------------------------------
// <copyright file="PullCommand.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Commands.RandomQuoteCommands;

using BaroBot.Database.Domain;
using BaroBot.Services;
using Discord;
using Discord.Interactions;
using Discord.Net;
using Discord.WebSocket;
using Microsoft.Extensions.Logging;

public partial class RandomQuote
{
    /// <summary>Draws uniformly across the caller's eligible message histories.</summary>
    /// <returns>The asynchronous operation.</returns>
    [SlashCommand("pull", "Show a random message from a channel you can read", runMode: RunMode.Async)]
    public async Task Execute()
    {
        if (Context.Guild is null || Context.User is not SocketGuildUser caller)
        {
            await RespondAsync("Use this command in a server.", ephemeral: true);
            return;
        }

        await DeferAsync(ephemeral: true);
        try
        {
            await PullAsync(caller);
        }
        catch (Exception exception)
        {
            _logger.LogError(
                LogDiagnostics.Sanitize(exception),
                "Random quote failed in guild {GuildId}: {ErrorType}",
                caller.Guild.Id,
                exception.GetType().Name);
            await FollowupAsync("I couldn't retrieve a quote. Please try again shortly.", ephemeral: true);
        }
    }

    /// <summary>
    /// Selects a message ID and its corresponding channel index using a zero-based offset across all message pools.
    /// </summary>
    /// <param name="pools">An array of message ID collections, each representing an eligible channel.</param>
    /// <param name="offset">The zero-based position of the message within the combined message pools.</param>
    /// <returns>
    /// A tuple containing the index of the channel within <paramref name="pools"/> and the selected message ID.
    /// </returns>
    /// <exception cref="ArgumentOutOfRangeException">
    /// Thrown when <paramref name="offset"/> is negative or greater than or equal to the total number of messages across all pools.
    /// </exception>
    /// <remarks>
    /// Using a uniformly random offset gives each message an equal probability of selection,
    /// regardless of the number of messages in its channel, without allocating a combined array.
    /// </remarks>
    internal static (int Channel, ulong MessageId) SelectMessage(ulong[][] pools, long offset)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(offset);
        for (int i = 0; i < pools.Length; i++)
        {
            if (offset < pools[i].Length)
                return (i, pools[i][offset]);

            offset -= pools[i].Length;
        }

        throw new ArgumentOutOfRangeException(nameof(offset));
    }

    /// <summary>
    /// Retrieves a selected quote from its original channel.
    /// </summary>
    /// <param name="channel">The channel to search.</param>
    /// <param name="id">The Discord message ID to retrieve.</param>
    /// <returns>A task that returns the message or <see langword="null"/> when the message no longer exists.</returns>
    private static async Task<IMessage?> FindAsync(SocketTextChannel channel, ulong id)
    {
        try
        {
            return await channel.GetMessageAsync(id);
        }
        catch (HttpException exception) when (exception.DiscordCode == DiscordErrorCode.UnknownMessage)
        {
            return null;
        }
    }

    /// <summary>
    /// Samples eligible message IDs, retries missing quotes and rechecks channel access before responding.
    /// </summary>
    /// <param name="caller">The guild member who requested the quote.</param>
    /// <returns>A task that completes after sending the quote or a private status message.</returns>
    private async Task PullAsync(SocketGuildUser caller)
    {
        SocketGuild guild = caller.Guild;
        IEnumerable<Category> records = await _database.FetchAsync<Category>(category => category.GuildId == guild.Id && category.PendingAction == null);
        HashSet<ulong> categories = records.Select(category => category.CategoryId).ToHashSet();
        SocketTextChannel[] channels = guild.TextChannels.Where(channel => Eligible(channel, caller, categories)).ToArray();

        Task<ulong[]?[]> loading = Task.WhenAll(channels.Select(_messages.GetIdsAsync));
        if (!loading.IsCompleted && await Task.WhenAny(loading, Task.Delay(2000)) != loading)
        {
            await FollowupAsync("I'm indexing channel history in the background. Try again shortly.", ephemeral: true);
            return;
        }

        ulong[]?[] results = await loading;
        if (results.Any(ids => ids is null))
        {
            await FollowupAsync("I couldn't load all eligible channels. Please try again shortly.", ephemeral: true);
            return;
        }

        ulong[][] pools = results.Select(ids => ids!).ToArray();
        for (int attempt = 0; attempt < 5; attempt++)
        {
            long total = pools.Sum(ids => (long)ids.Length);
            if (total == 0)
            {
                await FollowupAsync("There are no messages in channels available to you.", ephemeral: true);
                return;
            }

            var (slot, id) = SelectMessage(pools, Random.Shared.NextInt64(total));
            SocketTextChannel source = channels[slot];
            IMessage? message = await FindAsync(source, id);
            if (message is null)
            {
                // A deletion may have happened while the bot was offline.
                await _messages.ForgetAsync(source, id);
                pools[slot] = pools[slot].Where(other => other != id).ToArray();
                continue;
            }

            var current = guild.GetTextChannel(source.Id);
            if (current is null || guild.GetUser(caller.Id) is not { } member ||
                !Eligible(current, member, categories))
            {
                await FollowupAsync("Channel access changed. Please try again.", ephemeral: true);
                return;
            }

            string content = string.IsNullOrWhiteSpace(message.Content)
                ? "Open the original message to see its contents."
                : message.Content;
            var embed = new EmbedBuilder()
                .WithAuthor(message.Author.Username)
                .WithTitle($"Open original in #{current.Name}")
                .WithUrl(message.GetJumpUrl())
                .WithTimestamp(message.Timestamp)
                .WithDescription(BaroBot.Services.MessageLoggingService.Fit(content))
                .Build();
            await FollowupAsync(embed: embed, ephemeral: true, allowedMentions: AllowedMentions.None);
            return;
        }

        await FollowupAsync("Some indexed messages have been deleted. Please try again.", ephemeral: true);
    }
}
