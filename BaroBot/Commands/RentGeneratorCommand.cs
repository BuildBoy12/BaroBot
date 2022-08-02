// -----------------------------------------------------------------------
// <copyright file="RentGeneratorCommand.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Commands;

using BaroBot.API;
using BaroBot.Database;
using BaroBot.Database.Collections;
using BaroBot.Database.Models;
using Discord.Interactions;
using Discord.Rest;

/// <summary>
/// Contains the rent generator command.
/// </summary>
public class RentGeneratorCommand : InteractionModuleBase<SocketInteractionContext>
{
    private readonly RentGeneratorCollection rentGeneratorCollection;

    /// <summary>
    /// Initializes a new instance of the <see cref="RentGeneratorCommand"/> class.
    /// </summary>
    /// <param name="database">An instance of the <see cref="Database"/> class.</param>
    public RentGeneratorCommand(Database database)
    {
        rentGeneratorCollection = database.GetCollection<RentGeneratorCollection>()!;
    }

    /// <summary>
    /// Creates a new channel renter.
    /// </summary>
    /// <param name="name">The name of the channel renter.</param>
    /// <returns>>A <see cref="Task"/> representing the asynchronous operation.</returns>
    [SlashCommand("makegenerator", "Makes a new voice channel generator")]
    public async Task Execute([Summary("name", "The name of the rent generator")] string name)
    {
        if (!Context.User.IsStaff())
        {
            await RespondAsync("You must be a staff member to execute this command.");
            return;
        }

        if (Context.Guild == null)
        {
            await RespondAsync("You must use this command in a server!");
            return;
        }

        RestVoiceChannel restVoiceChannel = await Context.Guild.CreateVoiceChannelAsync(name);
        rentGeneratorCollection.Add(new RentGenerator(restVoiceChannel));
        await RespondAsync($"Created a rent generator with the name '{name}'");
    }
}