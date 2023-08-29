// -----------------------------------------------------------------------
// <copyright file="MusicService.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Services;

using Lavalink4NET;
using Microsoft.Extensions.Hosting;

/// <summary>
/// Handles music based services.
/// </summary>
public class MusicService : IHostedService
{
    private readonly IAudioService audioService;

    /// <summary>
    /// Initializes a new instance of the <see cref="MusicService"/> class.
    /// </summary>
    /// <param name="audioService">The audio service.</param>
    public MusicService(IAudioService audioService)
    {
        this.audioService = audioService;
    }

    /// <inheritdoc />
    public Task StartAsync(CancellationToken cancellationToken)
        => Task.CompletedTask;

    /// <inheritdoc />
    public Task StopAsync(CancellationToken cancellationToken)
        => Task.CompletedTask;
}