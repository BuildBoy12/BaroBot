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

/// <summary>
/// Contains the rent generator command.
/// </summary>
public class RentGeneratorCommand : InteractionModuleBase<SocketInteractionContext>
{
    private readonly DatabaseService _database;

    /// <summary>
    /// Initializes a new instance of the <see cref="RentGeneratorCommand"/> class.
    /// </summary>
    /// <param name="database">An instance of the <see cref="DatabaseService"/> class.</param>
    public RentGeneratorCommand(DatabaseService database)
    {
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
        await _database.SaveAsync(new RentGenerator(restVoiceChannel));
        await FollowupAsync($"Created a rent generator with the name '{name}'", ephemeral: true);
    }
}