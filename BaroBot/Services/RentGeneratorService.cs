// -----------------------------------------------------------------------
// <copyright file="RentGeneratorService.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Services;

using BaroBot.API;
using BaroBot.Database;
using BaroBot.Database.Collections;
using BaroBot.Database.Models;
using Discord;
using Discord.Rest;
using Discord.WebSocket;
using LiteDB;

/// <summary>
/// Manages channel renting.
/// </summary>
public class RentGeneratorService
{
    // TODO: Allow management without @everyone because text chat in voice channels can ligma balls
    private static readonly OverwritePermissions DefaultPermissions = new(
        viewChannel: PermValue.Allow,
        manageChannel: PermValue.Allow,
        connect: PermValue.Allow,
        speak: PermValue.Allow,
        moveMembers: PermValue.Allow,
        stream: PermValue.Allow,
        manageRoles: PermValue.Allow);

    private readonly Random random = new();
    private readonly DiscordSocketClient client;
    private readonly GuildConfigurationCollection configCollection;
    private readonly RentGeneratorCollection rentGeneratorCollection;
    private readonly RentedChannelCollection rentedChannelCollection;

    /// <summary>
    /// Initializes a new instance of the <see cref="RentGeneratorService"/> class.
    /// </summary>
    /// <param name="configCollection">The configured instance of the <see cref="GuildConfigurationCollection"/> class.</param>
    /// <param name="database">The instance of <see cref="LiteDatabase"/> containing the Collection.</param>
    /// <param name="client">An instance of the <see cref="DiscordSocketClient"/> class.</param>
    public RentGeneratorService(GuildConfigurationCollection configCollection, Database database, DiscordSocketClient client)
    {
        this.configCollection = configCollection;
        this.client = client;
        rentGeneratorCollection = database.GetCollection<RentGeneratorCollection>()!;
        rentedChannelCollection = database.GetCollection<RentedChannelCollection>()!;
        client.Ready += OnReady;
        client.UserVoiceStateUpdated += OnUserVoiceStateUpdated;
        client.ChannelDestroyed += OnChannelDestroyed;
        client.ChannelUpdated += ChannelUpdated;
    }

    /// <summary>
    /// Cleans up any generators that have been deleted.
    /// </summary>
    private Task OnReady()
    {
        foreach (RentGenerator rentGenerator in rentGeneratorCollection.FindAll())
        {
            SocketGuild guild = client.GetGuild(rentGenerator.GuildId);
            if (guild?.GetChannel(rentGenerator.ChannelId) == null)
                rentGeneratorCollection.Delete(rentGenerator.Id);
        }

        foreach (RentedChannel rentedChannel in rentedChannelCollection.FindAll())
        {
            SocketGuild guild = client.GetGuild(rentedChannel.GuildId);
            if (guild?.GetChannel(rentedChannel.ChannelId) is not SocketVoiceChannel channel || channel.ConnectedUsers.Count == 0)
                rentedChannelCollection.Delete(rentedChannel.Id);
        }

        return Task.CompletedTask;
    }

    private async Task OnUserVoiceStateUpdated(SocketUser user, SocketVoiceState oldState, SocketVoiceState newState)
    {
        RentedChannel? rentedChannel = rentedChannelCollection.Get(oldState.VoiceChannel);
        if (rentedChannel != null && oldState.VoiceChannel.ConnectedUsers.Count == 0)
        {
            await oldState.VoiceChannel.DeleteAsync();
            rentedChannelCollection.Delete(rentedChannel.Id);
        }

        RentGenerator? rentGenerator = rentGeneratorCollection.Get(newState.VoiceChannel);
        if (rentGenerator != null)
            await GenerateChannel(user, newState.VoiceChannel);
    }

    private Task OnChannelDestroyed(SocketChannel socketChannel)
    {
        RentGenerator? rentGenerator = rentGeneratorCollection.Get(socketChannel);
        if (rentGenerator != null)
            rentGeneratorCollection.Delete(rentGenerator.Id);

        return Task.CompletedTask;
    }

    private async Task ChannelUpdated(SocketChannel original, SocketChannel updated)
    {
        if (original is not SocketVoiceChannel || updated is not SocketVoiceChannel updatedVoiceChannel)
            return;

        RentedChannel? rentedChannel = rentedChannelCollection.Get(updatedVoiceChannel);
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
                permissionOverwrite.Permissions.MoveMembers == PermValue.Allow ||
                permissionOverwrite.Permissions.MuteMembers == PermValue.Allow)
            {
                await updatedVoiceChannel.AddPermissionOverwriteAsync(targetObject, permissions.Modify(
                    deafenMembers: PermValue.Inherit,
                    mentionEveryone: PermValue.Inherit,
                    moveMembers: PermValue.Inherit,
                    muteMembers: PermValue.Inherit));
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

        GuildConfig guildConfig = configCollection.GetOrCreate(guild);
        string name = guildConfig.RentNames.Count > 0
            ? guildConfig.RentNames[random.Next(guildConfig.RentNames.Count)]
            : "{0}'s Channel";

        string formattedName = string.Format(name, guildUser.Nickname ?? guildUser.Username);

        RestVoiceChannel rentedVoiceChannel = await guild.CreateVoiceChannelAsync(formattedName, channel =>
        {
            channel.CategoryId = voiceChannel.CategoryId;
            channel.Position = voiceChannel.Position;
            channel.PermissionOverwrites = voiceChannel.PermissionOverwrites.ToList();
        });

        await voiceChannel.AddPermissionOverwriteAsync(socketUser, DefaultPermissions);
        await guildUser.ModifyAsync(properties => properties.Channel = rentedVoiceChannel);
        rentedChannelCollection.Add(new RentedChannel(rentedVoiceChannel, socketUser));
    }
}