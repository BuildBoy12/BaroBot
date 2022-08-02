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
using BaroBot.Models;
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
    private readonly Config config;
    private readonly DiscordSocketClient client;
    private readonly RentGeneratorCollection rentGeneratorCollection;
    private readonly RentedChannelCollection rentedChannelCollection;

    /// <summary>
    /// Initializes a new instance of the <see cref="RentGeneratorService"/> class.
    /// </summary>
    /// <param name="config">The configured instance of the <see cref="Config"/> class.</param>
    /// <param name="database">The instance of <see cref="LiteDatabase"/> containing the Collection.</param>
    /// <param name="client">An instance of the <see cref="DiscordSocketClient"/> class.</param>
    public RentGeneratorService(Config config, Database database, DiscordSocketClient client)
    {
        this.config = config;
        this.client = client;
        rentGeneratorCollection = database.GetCollection<RentGeneratorCollection>()!;
        rentedChannelCollection = database.GetCollection<RentedChannelCollection>()!;
        client.Ready += OnReady;
        client.UserVoiceStateUpdated += OnUserVoiceStateUpdated;
        client.ChannelDestroyed += OnChannelDestroyed;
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
            if (guild?.GetChannel(rentedChannel.ChannelId) == null)
                rentGeneratorCollection.Delete(rentedChannel.Id);
        }

        return Task.CompletedTask;
    }

    private async Task OnUserVoiceStateUpdated(SocketUser user, SocketVoiceState oldState, SocketVoiceState newState)
    {
        RentedChannel? rentedChannel = rentedChannelCollection.Get(oldState.VoiceChannel);
        if (rentedChannel != null && oldState.VoiceChannel.Users.Count == 0)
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

        string name = config.RentNames[random.Next(config.RentNames.Count)];
        string formattedName = string.Format(name, guildUser.Nickname ?? guildUser.Username);

        // Dexter is a fucking nerd
        if (socketUser.Id == 337413243360509973)
            formattedName = "$30 Sandwich";

        RestVoiceChannel restVoiceChannel = await guild.CreateVoiceChannelAsync(formattedName, channel =>
        {
            channel.CategoryId = voiceChannel.Id;
            channel.Position = voiceChannel.Position;
            channel.PermissionOverwrites = voiceChannel.PermissionOverwrites.ToList();
        });

        await voiceChannel.AddPermissionOverwriteAsync(socketUser, DefaultPermissions);
        await guildUser.ModifyAsync(properties => properties.Channel = restVoiceChannel);
        rentedChannelCollection.Add(new RentedChannel(voiceChannel, socketUser));
    }
}