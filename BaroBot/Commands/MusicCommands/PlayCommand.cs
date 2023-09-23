// -----------------------------------------------------------------------
// <copyright file="PlayCommand.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Commands.MusicCommands;

using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Discord.Interactions;
using Lavalink4NET.Players;
using Lavalink4NET.Rest.Entities.Tracks;
using Lavalink4NET.Tracks;

public partial class MusicCommand
{
    /// <summary>
    /// Represents multiple music services.
    /// </summary>
    public enum Service
    {
        /// <summary>
        /// No service.
        /// </summary>
        None,

        /// <summary>
        /// The youtube service.
        /// </summary>
        Youtube,

        /// <summary>
        /// The Spotify service.
        /// </summary>
        Spotify,

        /// <summary>
        /// The Soundcloud service.
        /// </summary>
        Soundcloud,

        /// <summary>
        /// The Deezer service.
        /// </summary>
        Deezer,

        /// <summary>
        /// The Apple Music service.
        /// </summary>
        AppleMusic,

        /// <summary>
        /// The Yandex service.
        /// </summary>
        Yandex,
    }

    /// <summary>
    /// Plays music asynchronously.
    /// </summary>
    /// <param name="query">The search query.</param>
    /// <param name="service">The place to search.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    [SlashCommand("play", "Adds a song to the player's queue")]
    public async Task Play(string query, Service service = Service.None)
    {
        await DeferAsync();
        LavalinkPlayer? player = await GetPlayerAsync();
        if (player is null)
            return;

        LavalinkTrack? track = await QueryTrackAsync(query, service);
        if (track is null)
        {
            await FollowupAsync("No results.");
            return;
        }

        await player.PlayAsync(track);
        await FollowupAsync($"🔈 Added to queue: {track.Uri}");
    }

    [GeneratedRegex(@"[-a-zA-Z0-9@:%._\+~#=]{1,256}\.[a-zA-Z0-9()]{1,6}\b([-a-zA-Z0-9()@:%_\+.~#?&//=]*)", RegexOptions.IgnoreCase | RegexOptions.Compiled, "en-US")]
    private static partial Regex UrlRegex();

    [GeneratedRegex(@"^(http\:\/\/)?(www\.youtube\.com|youtu\.?be)\/.+$", RegexOptions.IgnoreCase | RegexOptions.Compiled, "en-US")]
    private static partial Regex YoutubeRegex();

    [GeneratedRegex(@"/^(spotify:|https://[a-z]+\.spotify\.com/)/", RegexOptions.IgnoreCase | RegexOptions.Compiled, "en-US")]
    private static partial Regex SpotifyRegex();

    private async Task<LavalinkTrack?> QueryTrackAsync(string query, Service service)
    {
        if (service is not Service.None)
            return await _audioService.Tracks.LoadTrackAsync(query, GetModeFromService(service));

        if (!UrlRegex().Match(query).Success || YoutubeRegex().Match(query).Success)
            return await _audioService.Tracks.LoadTrackAsync(query, TrackSearchMode.YouTube);

        if (SpotifyRegex().Match(query).Success)
            return await _audioService.Tracks.LoadTrackAsync(query, TrackSearchMode.Spotify);

        return await _audioService.Tracks.LoadTrackAsync(query, TrackSearchMode.SoundCloud);
    }

    private TrackSearchMode GetModeFromService(Service service)
    {
        switch (service)
        {
            case Service.Youtube:
                return TrackSearchMode.YouTube;
            case Service.Spotify:
                return TrackSearchMode.Spotify;
            case Service.Soundcloud:
                return TrackSearchMode.SoundCloud;
            case Service.Deezer:
                return TrackSearchMode.Deezer;
            case Service.AppleMusic:
                return TrackSearchMode.AppleMusic;
            case Service.Yandex:
                return TrackSearchMode.YandexMusic;
            case Service.None:
            default:
                return TrackSearchMode.None;
        }
    }
}