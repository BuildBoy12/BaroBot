// -----------------------------------------------------------------------
// <copyright file="RentGeneratorService.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Services;

using BaroBot.API;
using BaroBot.Database.Domain;
using Discord;
using Discord.Rest;
using Discord.WebSocket;
using Microsoft.Extensions.Hosting;

/// <summary>
/// Manages channel renting.
/// </summary>
public class RentGeneratorService : IHostedService
{
    private static readonly OverwritePermissions DefaultPermissions = new(
        viewChannel: PermValue.Allow,
        manageChannel: PermValue.Allow,
        connect: PermValue.Allow,
        speak: PermValue.Allow,
        moveMembers: PermValue.Allow,
        manageRoles: PermValue.Allow,
        stream: PermValue.Allow);

    private readonly Random _random = new();
    private readonly DiscordSocketClient _client;
    private readonly DatabaseService _database;

    /// <summary>
    /// Initializes a new instance of the <see cref="RentGeneratorService"/> class.
    /// </summary>
    /// <param name="database">The instance of <see cref="DatabaseService"/> containing the database instance.</param>
    /// <param name="client">An instance of the <see cref="DiscordSocketClient"/> class.</param>
    public RentGeneratorService(DatabaseService database, DiscordSocketClient client)
    {
        _client = client;
        _database = database;
    }

    /// <inheritdoc />
    public Task StartAsync(CancellationToken cancellationToken)
    {
        _client.Ready += OnReady;
        _client.UserVoiceStateUpdated += OnUserVoiceStateUpdated;
        _client.ChannelDestroyed += OnChannelDestroyed;
        _client.ChannelUpdated += ChannelUpdated;

        Log.Info("Started RentGenerator Service");
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task StopAsync(CancellationToken cancellationToken)
    {
        _client.Ready -= OnReady;
        _client.UserVoiceStateUpdated -= OnUserVoiceStateUpdated;
        _client.ChannelDestroyed -= OnChannelDestroyed;
        _client.ChannelUpdated -= ChannelUpdated;

        Log.Info("Stopped RentGenerator Service");
        return Task.CompletedTask;
    }

    /// <summary>
    /// Cleans up any generators that have been deleted.
    /// </summary>
    private async Task OnReady()
    {
        foreach (RentGenerator rentGenerator in await _database.FetchAsync<RentGenerator>())
        {
            SocketGuild? guild = _client.GetGuild(rentGenerator.GuildId);
            if (guild?.GetChannel(rentGenerator.ChannelId) == null)
                await _database.DeleteAsync(rentGenerator);
        }

        foreach (RentedChannel rentedChannel in await _database.FetchAsync<RentedChannel>())
        {
            SocketGuild? guild = _client.GetGuild(rentedChannel.GuildId);
            if (guild?.GetChannel(rentedChannel.ChannelId) is not SocketVoiceChannel channel)
            {
                await _database.DeleteAsync(rentedChannel);
                continue;
            }

            if (channel.ConnectedUsers.Count != 0)
                continue;

            await _database.DeleteAsync(rentedChannel);
            await channel.DeleteAsync();
        }
    }

    private async Task OnUserVoiceStateUpdated(SocketUser user, SocketVoiceState oldState, SocketVoiceState newState)
    {
        if (oldState.VoiceChannel != null)
        {
            RentedChannel? rentedChannel = await _database.FetchOneAsync<RentedChannel>(rentedChannel => rentedChannel.ChannelId == oldState.VoiceChannel.Id);
            if (rentedChannel != null && oldState.VoiceChannel.ConnectedUsers.Count == 0)
            {
                await oldState.VoiceChannel.DeleteAsync();
                await _database.DeleteAsync(rentedChannel);
            }
        }

        if (newState.VoiceChannel != null)
        {
            RentGenerator? rentGenerator = await _database.FetchOneAsync<RentGenerator>(rentGenerator => rentGenerator.ChannelId == newState.VoiceChannel.Id);
            if (rentGenerator != null)
                await GenerateChannel(user, newState.VoiceChannel);
        }
    }

    private async Task OnChannelDestroyed(SocketChannel socketChannel)
    {
        RentGenerator? rentGenerator = await _database.FetchOneAsync<RentGenerator>(rentGenerator => rentGenerator.ChannelId == socketChannel.Id);
        if (rentGenerator != null)
            await _database.DeleteAsync(rentGenerator);

        RentedChannel? rentedChannel = await _database.FetchOneAsync<RentedChannel>(rentedChannel => rentedChannel.ChannelId == socketChannel.Id);
        if (rentedChannel is not null)
            await _database.DeleteAsync(rentedChannel);
    }

    private async Task ChannelUpdated(SocketChannel original, SocketChannel updated)
    {
        if (original is not SocketVoiceChannel || updated is not SocketVoiceChannel updatedVoiceChannel)
            return;

        RentedChannel? rentedChannel = await _database.FetchOneAsync<RentedChannel>(rentedChannel => rentedChannel.ChannelId == updatedVoiceChannel.Id);
        if (rentedChannel == null)
            return;

        foreach (Overwrite permissionOverwrite in updatedVoiceChannel.PermissionOverwrites.ToList())
        {
            dynamic targetObject = permissionOverwrite.TargetType == PermissionTarget.Role
                ? updatedVoiceChannel.Guild.GetRole(permissionOverwrite.TargetId)
                : updatedVoiceChannel.Guild.GetUser(permissionOverwrite.TargetId);

            if (updatedVoiceChannel.GetPermissionOverwrite(targetObject) is not OverwritePermissions permissions)
                return;

            if (permissionOverwrite.Permissions.DeafenMembers == PermValue.Allow ||
                permissionOverwrite.Permissions.MentionEveryone == PermValue.Allow ||
                permissionOverwrite.Permissions.MuteMembers == PermValue.Allow ||
                permissionOverwrite.Permissions.ManageWebhooks == PermValue.Allow ||
                permissionOverwrite.Permissions.CreateInstantInvite == PermValue.Allow)
            {
                await updatedVoiceChannel.AddPermissionOverwriteAsync(targetObject, permissions.Modify(
                    deafenMembers: PermValue.Inherit,
                    mentionEveryone: PermValue.Inherit,
                    muteMembers: PermValue.Inherit,
                    manageWebhooks: PermValue.Inherit,
                    createInstantInvite: PermValue.Inherit));
            }
        }
    }

    private async Task GenerateChannel(SocketUser socketUser, IVoiceChannel voiceChannel)
    {
        if (voiceChannel.Guild is not SocketGuild guild)
        {
            Log.Error("[RGS] Unable to find guild!");
            return;
        }

        SocketGuildUser guildUser = guild.GetUser(socketUser.Id);
        if (guildUser == null)
        {
            Log.Error("[RGS] Unable to find guild user!");
            return;
        }

        GuildConfig? guildConfig = await _database.FetchOneAsync<GuildConfig>(config => config.GuildId == guild.Id);
        if (guildConfig is null)
        {
            guildConfig = new GuildConfig(guild);
            await _database.SaveAsync(guildConfig);
        }

        string name = guildConfig.RentNames.Count > 0
            ? guildConfig.RentNames[_random.Next(guildConfig.RentNames.Count)]
            : "{0}'s Channel";

        string formattedName = string.Format(name, guildUser.DisplayName);

        RestVoiceChannel rentedVoiceChannel = await guild.CreateVoiceChannelAsync(formattedName, channel =>
        {
            channel.CategoryId = voiceChannel.CategoryId;
            channel.Position = voiceChannel.Position;
            channel.PermissionOverwrites = voiceChannel.PermissionOverwrites.ToList();
        });

        await guildUser.ModifyAsync(properties => properties.Channel = rentedVoiceChannel);
        await rentedVoiceChannel.AddPermissionOverwriteAsync(socketUser, DefaultPermissions);
        await _database.SaveAsync(new RentedChannel(rentedVoiceChannel, socketUser));
    }
}