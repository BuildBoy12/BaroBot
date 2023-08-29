// -----------------------------------------------------------------------
// <copyright file="MusicCommand.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Commands.MusicCommands;

using System.Threading.Tasks;
using BaroBot.API;
using Discord.Interactions;
using Lavalink4NET;
using Lavalink4NET.DiscordNet;
using Lavalink4NET.Players;
using Lavalink4NET.Players.Vote;

/// <summary>
/// Contains all music related commands.
/// </summary>
[RequireContext(ContextType.Guild)]
public partial class MusicCommand : InteractionModuleBase<SocketInteractionContext>
{
    private readonly IAudioService audioService;

    /// <summary>
    /// Initializes a new instance of the <see cref="MusicCommand"/> class.
    /// </summary>
    /// <param name="audioService">The audio service.</param>
    public MusicCommand(IAudioService audioService)
    {
        this.audioService = audioService;
    }

    /// <summary>
    /// Gets the guild player asynchronously.
    /// </summary>
    /// <param name="connectToVoiceChannel">
    /// A value indicating whether to connect to a voice channel.
    /// </param>
    /// <returns>
    /// A task that represents the asynchronous operation. The task result is the lavalink player.
    /// </returns>
    private async ValueTask<LavalinkPlayer?> GetPlayerAsync(bool connectToVoiceChannel = true)
    {
        PlayerRetrieveOptions retrieveOptions = new(connectToVoiceChannel ? PlayerChannelBehavior.Join : PlayerChannelBehavior.None);

        PlayerResult<VoteLavalinkPlayer> result = await audioService.Players.RetrieveAsync(Context, PlayerFactory.Vote, retrieveOptions);

        if (result.IsSuccess)
            return result.Player;

        string errorMessage = result.Status switch
        {
            PlayerRetrieveStatus.UserNotInVoiceChannel => "You are not connected to a voice channel.",
            PlayerRetrieveStatus.BotNotConnected => "The bot is currently not connected.",
            _ => "Unknown error.",
        };

        Log.Error($"[{result.Status}] {errorMessage}");
        await FollowupAsync(errorMessage);
        return null;
    }
}