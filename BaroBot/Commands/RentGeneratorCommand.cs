// -----------------------------------------------------------------------
// <copyright file="RentGeneratorCommand.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Commands;

using BaroBot.Database.Domain;
using BaroBot.Services;
using Discord;
using Discord.Interactions;
using Discord.Rest;
using Microsoft.Extensions.Logging;

/// <summary>
/// Contains the rent generator command.
/// </summary>
public class RentGeneratorCommand : InteractionModuleBase<SocketInteractionContext>
{
    private readonly DatabaseService _database;
    private readonly ILogger<RentGeneratorCommand> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="RentGeneratorCommand"/> class.
    /// </summary>
    /// <param name="database">An instance of the <see cref="DatabaseService"/> class.</param>
    /// <param name="logger">The host logger for structured operational events.</param>
    public RentGeneratorCommand(DatabaseService database, ILogger<RentGeneratorCommand> logger)
    {
        _logger = logger;
        _database = database;
    }

    /// <summary>
    /// Creates a new channel renter.
    /// </summary>
    /// <param name="name">The name of the channel renter.</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation.</returns>
    [RequireContext(ContextType.Guild)]
    [DefaultMemberPermissions(GuildPermission.ManageChannels)]
    [RequireUserPermission(GuildPermission.ManageChannels)]
    [RequireBotPermission(GuildPermission.ManageChannels | GuildPermission.MoveMembers | GuildPermission.ManageRoles)]
    [SlashCommand("makegenerator", "Makes a new voice channel generator")]
    public async Task Execute([Summary("name", "The name of the rent generator")] string name)
    {
        await DeferAsync(ephemeral: true);
        RestVoiceChannel restVoiceChannel = await Context.Guild.CreateVoiceChannelAsync(name);
        await using var creation = new DiscordCreation(Context.Guild.Id, _logger);
        creation.Track(restVoiceChannel.Id, () => DiscordCreation.UndoChannelAsync(Context.Guild, restVoiceChannel, null));
        await creation.SaveAsync(
            () => _database.SaveAsync(new RentGenerator(restVoiceChannel)),
            async () => await _database.FetchOneAsync<RentGenerator>(
                x => x.GuildId == Context.Guild.Id && x.ChannelId == restVoiceChannel.Id) is not null);
        await FollowupAsync($"Created a rent generator with the name '{name}'", ephemeral: true);
    }
}
