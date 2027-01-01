// -----------------------------------------------------------------------
// <copyright file="CategoryCommand.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Commands.CategoryCommands;

using BaroBot.Database.Domain;
using BaroBot.Events;
using BaroBot.Events.Events;
using BaroBot.Services;
using Discord;
using Discord.Interactions;
using Discord.WebSocket;
using Microsoft.Extensions.Logging;

/// <summary>
/// Contains commands related to managing categories.
/// </summary>
[RequireContext(ContextType.Guild)]
[DefaultMemberPermissions(GuildPermission.ManageChannels | GuildPermission.ManageRoles)]
[RequireUserPermission(GuildPermission.ManageChannels | GuildPermission.ManageRoles)]
[RequireBotPermission(GuildPermission.ManageChannels | GuildPermission.ManageRoles)]
[Group("category", "Commands related to managing categories")]
public partial class CategoryCommand : InteractionModuleBase<SocketInteractionContext>
{
    private readonly DatabaseService _database;
    private readonly DiscordSocketClient _client;
    private readonly IEventDispatcher _eventDispatcher;
    private readonly ILogger<CategoryCommand> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="CategoryCommand"/> class.
    /// </summary>
    /// <param name="database">An instance of the <see cref="DatabaseService"/> class.</param>
    /// <param name="client">An instance of the <see cref="DiscordSocketClient"/> class.</param>
    /// <param name="eventDispatcher">An instance of the <see cref="IEventDispatcher"/>.</param>
    /// <param name="logger">The host logger for structured operational events.</param>
    public CategoryCommand(
        DatabaseService database,
        DiscordSocketClient client,
        IEventDispatcher eventDispatcher,
        ILogger<CategoryCommand> logger)
    {
        _logger = logger;
        _database = database;
        _client = client;
        _eventDispatcher = eventDispatcher;
    }

    /// <summary>
    /// Determines whether a saved category qualifies for automatic Steam role checks.
    /// </summary>
    /// <param name="category">The saved category to evaluate.</param>
    /// <returns>
    /// <see langword="true"/> if the role is approved for self-assignment and the Steam app ID is positive, otherwise
    /// <see langword="false"/>.
    /// </returns>
    internal static bool ShouldQueueGrants(Category category) => category.SelfAssignable && category.GameId > 0;

    /// <summary>
    /// Looks up a category registration by Discord category ID.
    /// </summary>
    /// <param name="categoryChannel">The category channel to look up.</param>
    /// <param name="guild">The guild that owns the registration.</param>
    /// <returns>A task that returns the first matching registration or <see langword="null"/> if there is no match.</returns>
    private async Task<Category?> GetCategory(SocketCategoryChannel categoryChannel, SocketGuild guild)
    {
        return await _database.FetchOneAsync<Category>(category =>
            category.CategoryId == categoryChannel.Id && category.GuildId == guild.Id);
    }

    /// <summary>
    /// Looks up a category registration by trimmed, case-insensitive name.
    /// </summary>
    /// <param name="categoryName">The name to match.</param>
    /// <param name="guild">The guild that owns the registration.</param>
    /// <returns>A task that returns the first matching registration or <see langword="null"/> if there is no match.</returns>
    private async Task<Category?> GetCategory(string categoryName, SocketGuild guild)
    {
        return await _database.FetchOneAsync<Category>(category =>
             category.Name.Trim().ToLower() == categoryName.Trim().ToLower() && category.GuildId == guild.Id);
    }

    /// <summary>
    /// Looks up a category registration by role ID.
    /// </summary>
    /// <param name="role">The role associated with the category.</param>
    /// <param name="guild">The guild that owns the registration.</param>
    /// <returns>A task that returns the first matching registration or <see langword="null"/> if there is no match.</returns>
    private async Task<Category?> GetCategory(IRole role, SocketGuild guild)
    {
        return await _database.FetchOneAsync<Category>(category =>
            category.RoleId == role.Id && category.GuildId == guild.Id);
    }

    /// <summary>
    /// Schedules any eligible Steam role checks and confirms the saved category to the caller.
    /// </summary>
    /// <param name="category">The registration that has already been persisted.</param>
    /// <param name="message">The confirmation text to include in the private follow-up.</param>
    /// <returns>A task that completes after the follow-up, including a warning when scheduling failed.</returns>
    private async Task NotifySavedAsync(Category category, string message)
    {
        if (ShouldQueueGrants(category))
        {
            try
            {
                await _eventDispatcher.RaiseCategoryCreatedAsync(new CategoryCreatedEvent(category));
            }
            catch (Exception error)
            {
                _logger.LogError(
                    LogDiagnostics.Sanitize(error),
                    "Steam scheduling failed for saved category {CategoryId} ({ErrorType}).",
                    category.CategoryId,
                    error.GetType().Name);
                message += " Automatic grants could not be queued. Members can run /steam sync.";
            }
        }

        await FollowupAsync(message, ephemeral: true);
    }
}
