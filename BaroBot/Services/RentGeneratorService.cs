// -----------------------------------------------------------------------
// <copyright file="RentGeneratorService.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Services;

using System.Threading.Channels;
using BaroBot.API;
using BaroBot.Database.Domain;
using Discord;
using Discord.Net;
using Discord.WebSocket;
using Microsoft.Extensions.Hosting;

/// <summary>
/// Creates rooms on actual joins and reconciles only available guilds.
/// </summary>
/// <param name="database">The instance of <see cref="DatabaseService"/> containing the database instance.</param>
/// <param name="client">An instance of the <see cref="DiscordSocketClient"/> class.</param>
public sealed class RentGeneratorService(DatabaseService database, DiscordSocketClient client) : BackgroundService
{
    private static readonly OverwritePermissions DefaultPermissions = new(
        viewChannel: PermValue.Allow,
        manageChannel: PermValue.Allow,
        connect: PermValue.Allow,
        speak: PermValue.Allow,
        moveMembers: PermValue.Allow,
        stream: PermValue.Allow);

    private readonly Channel<bool> _ready = Channel.CreateBounded<bool>(1);
    private readonly SemaphoreSlim[] _gates = Enumerable.Range(0, 32).Select(_ => new SemaphoreSlim(1, 1)).ToArray();

    /// <inheritdoc />
    public override async Task StartAsync(CancellationToken cancellationToken)
    {
        await base.StartAsync(cancellationToken);
        client.Ready += OnReady;
        client.GuildAvailable += OnGuildAvailable;
        client.UserVoiceStateUpdated += OnUserVoiceStateUpdated;
        client.ChannelDestroyed += OnChannelDestroyed;
    }

    /// <inheritdoc />
    public override Task StopAsync(CancellationToken cancellationToken)
    {
        client.Ready -= OnReady;
        client.GuildAvailable -= OnGuildAvailable;
        client.UserVoiceStateUpdated -= OnUserVoiceStateUpdated;
        client.ChannelDestroyed -= OnChannelDestroyed;
        _ready.Writer.TryComplete();
        return base.StopAsync(cancellationToken);
    }

    /// <summary>
    /// Determines whether a user has joined, left, or switched voice channels.
    /// </summary>
    /// <param name="oldId">The ID of the previous voice channel, or <see langword="null"/> if disconnected.</param>
    /// <param name="newId">The ID of the current voice channel, or <see langword="null"/> if disconnected.</param>
    /// <returns>
    /// <see langword="true"/> if the voice channel has changed, or <see langword="false"/> otherwise.
    /// </returns>
    internal static bool ChangedChannel(ulong? oldId, ulong? newId) => oldId != newId;

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var signal in _ready.Reader.ReadAllAsync(stoppingToken))
        {
            await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
            try
            {
                foreach (var row in await database.FetchAsync<RentGenerator>())
                    await ReconcileAsync(row.GuildId, row.ChannelId, false, stoppingToken);
                foreach (var row in await database.FetchAsync<RentedChannel>())
                    await ReconcileAsync(row.GuildId, row.ChannelId, true, stoppingToken);
            }
            catch (Exception e) when (!stoppingToken.IsCancellationRequested)
            {
                Log.Error($"Voice reconciliation failed ({e.GetType().Name}).");
            }
        }
    }

    private Task OnGuildAvailable(SocketGuild guild) => OnReady();

    private Task OnReady()
    {
        // Multiple ready notifications only need one reconciliation pass.
        _ready.Writer.TryWrite(true);
        return Task.CompletedTask;
    }

    private async Task ReconcileAsync(ulong guildId, ulong channelId, bool rental, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (client.GetGuild(guildId) is not { IsSynced: true } guild || !((IGuild)guild).Available)
            return;

        try
        {
            if (guild.GetChannel(channelId) is SocketVoiceChannel voice)
            {
                if (rental)
                    await RemoveEmptyAsync(voice);
                return;
            }

            // Missing from the socket cache is inconclusive. Keep the record unless
            // Discord confirms the channel is gone or sends ChannelDestroyed.
            await client.Rest.GetChannelAsync(channelId, new RequestOptions { CancelToken = token });
        }
        catch (HttpException e) when (e.DiscordCode == DiscordErrorCode.UnknownChannel)
        {
            await database.ForgetVoiceChannelAsync(guildId, channelId);
        }
        catch (Exception e) when (!token.IsCancellationRequested)
        {
            Log.Warn($"Skipped voice cleanup for {channelId} ({e.GetType().Name}).");
        }
    }

    private async Task OnUserVoiceStateUpdated(SocketUser user, SocketVoiceState before, SocketVoiceState after)
    {
        if (!ChangedChannel(before.VoiceChannel?.Id, after.VoiceChannel?.Id))
            return;

        if (before.VoiceChannel is { } previous)
        {
            try
            {
                await RemoveEmptyAsync(previous);
            }
            catch (Exception e)
            {
                Log.Warn($"Could not clean room {previous.Id} ({e.GetType().Name}).");
            }
        }

        if (user.IsBot || after.VoiceChannel is not { } next || !((IGuild)next.Guild).Available)
            return;

        var gate = _gates[(int)(user.Id % (ulong)_gates.Length)];
        await gate.WaitAsync();
        try
        {
            var generator = await database.FetchOneAsync<RentGenerator>(g => g.GuildId == next.Guild.Id && g.ChannelId == next.Id);
            if (generator is not null && next.Guild.GetUser(user.Id) is { } member && member.VoiceChannel?.Id == next.Id)
                await GenerateAsync(member, next);
        }
        catch (Exception e)
        {
            Log.Error($"Rental generation failed in {next.Id} ({e.GetType().Name}).");
        }
        finally
        {
            gate.Release();
        }
    }

    private async Task OnChannelDestroyed(SocketChannel channel)
    {
        if (channel is not SocketVoiceChannel voice)
            return;

        try
        {
            await database.ForgetVoiceChannelAsync(voice.Guild.Id, voice.Id);
        }
        catch (Exception e)
        {
            Log.Error($"Voice cleanup failed for {voice.Id} ({e.GetType().Name}).");
        }
    }

    private async Task RemoveEmptyAsync(SocketVoiceChannel channel)
    {
        if (!((IGuild)channel.Guild).Available || channel.ConnectedUsers.Count != 0)
            return;

        var gate = _gates[(int)(channel.Id % (ulong)_gates.Length)];
        await gate.WaitAsync();
        try
        {
            var row = await database.FetchOneAsync<RentedChannel>(x => x.ChannelId == channel.Id && x.GuildId == channel.Guild.Id);
            if (row is null || !((IGuild)channel.Guild).Available ||
                channel.Guild.GetVoiceChannel(channel.Id) is not { } live || live.ConnectedUsers.Count != 0)
                return;

            try
            {
                await live.DeleteAsync();
            }
            catch (HttpException e) when (e.DiscordCode == DiscordErrorCode.UnknownChannel) { }
            await database.ForgetVoiceChannelAsync(row.GuildId, row.ChannelId);
        }
        finally
        {
            gate.Release();
        }
    }

    private async Task GenerateAsync(SocketGuildUser member, SocketVoiceChannel generator)
    {
        var guild = generator.Guild;
        var config = await database.FetchOneAsync<GuildConfig>(c => c.GuildId == guild.Id) ?? new GuildConfig(guild);
        var names = config.RentNames;
        string template = names is { Count: > 0 } ? names[Random.Shared.Next(names.Count)] : "{0}'s Room";
        string name = template.Replace("{0}", member.DisplayName);
        var room = await guild.CreateVoiceChannelAsync(name, properties =>
        {
            properties.CategoryId = generator.CategoryId;
            properties.Position = generator.Position;
            properties.PermissionOverwrites = generator.PermissionOverwrites.ToList();
        });

        try
        {
            await database.SaveAsync(new RentedChannel(room, member));
            await room.AddPermissionOverwriteAsync(member, DefaultPermissions);
            if (member.VoiceChannel?.Id != generator.Id)
                throw new InvalidOperationException("The member already left the generator.");
            await member.ModifyAsync(properties => properties.Channel = room);
        }
        catch
        {
            // Compensate only for the room created by this request.
            if (((IGuild)guild).Available && guild.GetVoiceChannel(room.Id) is { ConnectedUsers.Count: 0 })
            {
                await room.DeleteAsync();
                await database.ForgetVoiceChannelAsync(guild.Id, room.Id);
            }

            throw;
        }
    }
}
