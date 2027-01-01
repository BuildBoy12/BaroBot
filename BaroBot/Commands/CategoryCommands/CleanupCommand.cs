// -----------------------------------------------------------------------
// <copyright file="CleanupCommand.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Commands.CategoryCommands;

using System.Text.Json;
using BaroBot.API;
using BaroBot.Database.Domain;
using BaroBot.Services;
using Discord;
using Discord.Interactions;
using Discord.Net;
using Discord.WebSocket;
using Microsoft.Extensions.Logging;

public partial class CategoryCommand
{
    /// <summary>Lists interrupted operations for the current guild, including deleted category IDs.</summary>
    /// <returns>A task that privately reports the commands needed to resume.</returns>
    [SlashCommand("pending", "List confirmed category operations that still need cleanup")]
    public async Task Pending()
    {
        await DeferAsync(ephemeral: true);
        var rows = await _database.FetchAsync<Category>(x => x.GuildId == Context.Guild.Id && x.PendingAction != null);
        var commands = rows.Select(row => $"/category resume category-id:{row.CategoryId} operation:{CategoryCleanup.Read(row).Operation}");
        string text = string.Join("\n", commands);
        await FollowupAsync(string.IsNullOrEmpty(text) ? "No pending operations." : text[..Math.Min(text.Length, 1900)], ephemeral: true);
    }

    /// <summary>Resumes a previously confirmed operation even if the source category no longer exists.</summary>
    /// <param name="categoryId">The original Discord category ID as decimal text.</param>
    /// <param name="operation">The previously confirmed action, archive or remove.</param>
    /// <returns>A task that reports completion or explains why cleanup was paused.</returns>
    [SlashCommand("resume", "Resume an interrupted category operation using its original ID")]
    public async Task Resume(
        [Summary("category-id", "Original category ID shown by /category pending")] string categoryId,
        [Summary("operation", "Type archive or remove to confirm the saved operation")] string operation)
    {
        if (!ulong.TryParse(categoryId, out ulong id) || id == 0 || operation is not ("archive" or "remove"))
        {
            await RespondAsync("Supply the original ID and type archive or remove.", ephemeral: true);
            return;
        }

        await CleanupAsync(id, operation, id.ToString(), true);
    }

    /// <summary>Serializes confirmation, plan persistence and recovery with other guild mutations.</summary>
    /// <param name="id">The source category ID.</param>
    /// <param name="operation">The requested action.</param>
    /// <param name="confirm">The administrator’s confirmation of the source ID.</param>
    /// <param name="resume">Whether a persisted plan is required.</param>
    /// <returns>A task that reports the outcome privately.</returns>
    private async Task CleanupAsync(ulong id, string operation, string confirm, bool resume)
    {
        await DeferAsync(ephemeral: true);
        var guild = Context.Guild;
        using var lease = await DiscordCreation.EnterGuildAsync(guild.Id);
        var row = await _database.FetchOneAsync<Category>(x => x.GuildId == guild.Id && x.CategoryId == id);
        if (row is null || (resume && row.PendingAction is null))
        {
            await FollowupAsync("No matching registration or pending operation.", ephemeral: true);
            return;
        }

        if (!row.BotOwned)
        {
            if (!resume && operation == "remove" && row.PendingAction is null)
            {
                await _database.DeleteAsync(row);
                await FollowupAsync("Unlinked the import. Discord resources were kept.", ephemeral: true);
            }
            else
            {
                await FollowupAsync("Imported categories may only be unlinked.", ephemeral: true);
            }

            return;
        }

        if (confirm != id.ToString())
        {
            string warning = operation == "archive"
                ? "This replaces child permissions, moves the channels and deletes the source and its role."
                : "This deletes the category, every child channel and its role.";
            await FollowupAsync($"{warning} Repeat with confirm set to {id}.", ephemeral: true);
            return;
        }

        if (Context.User is not SocketGuildUser caller || !guild.IsSynced || !((IGuild)guild).Available)
        {
            await FollowupAsync("Guild state is unavailable. Try again later.", ephemeral: true);
            return;
        }

        var config = await _database.FetchOneAsync<GuildConfig>(x => x.GuildId == guild.Id);
        ulong destination = operation == "archive" ? config?.ArchiveCategoryId ?? 0 : 0;
        if (!CategoryCleanup.CanRemoveSource(id, config?.ArchiveCategoryId) || (operation == "archive" &&
            (guild.GetCategoryChannel(destination) is not { } target || !GameRolePolicy.CanManageChannel(caller, target) ||
             !CategoryCleanup.AllowsDestination(await GetCategory(target, guild)))))
        {
            await FollowupAsync("Check the dedicated archive destination and its management permissions.", ephemeral: true);
            return;
        }

        if (row.PendingAction is null)
        {
            if (guild.GetCategoryChannel(id) is not { } parent || !GameRolePolicy.CanManageChannel(caller, parent) ||
                GameRolePolicy.ResolveOwned(guild, row) is not { } role || !GameRolePolicy.CanManage(guild, caller, role))
            {
                await FollowupAsync("Check ownership, permissions and the role hierarchy.", ephemeral: true);
                return;
            }

            var children = parent.Channels.ToArray();
            if (children.Any(child => !GameRolePolicy.CanManageChannel(caller, child)))
            {
                await FollowupAsync("Every child must be manageable by you and the bot.", ephemeral: true);
                return;
            }

            var request = new CategoryCleanup(guild.Id, id, row.RoleId, destination, children.Select(x => x.Id).ToArray());
            row = await _database.BeginCleanupAsync(row, JsonSerializer.Serialize(request));
            if (row is null)
            {
                await FollowupAsync("The registration changed. Review it before retrying.", ephemeral: true);
                return;
            }
        }

        var plan = CategoryCleanup.Read(row);
        if (plan.Operation != operation || plan.DestinationId != destination)
        {
            await FollowupAsync("The saved action or archive destination differs. Check /category pending and restore the original destination.", ephemeral: true);
            return;
        }

        try
        {
            await FinishCleanupAsync(row, plan, caller);
        }
        catch (Exception error)
        {
            _logger.LogError(
                LogDiagnostics.Sanitize(error),
                "Category cleanup paused for {GuildId}/{CategoryId} ({ErrorType}).",
                guild.Id,
                id,
                error.GetType().Name);
            await FollowupAsync(
                $"Check the original channels and archive permissions, then retry /category resume category-id:{id} operation:{operation}.",
                ephemeral: true);
            return;
        }

        await FollowupAsync(operation == "archive" ? "Archived the category." : "Removed the category.", ephemeral: true);
    }

    /// <summary>Reconciles the saved plan against a fresh Discord inventory before each destructive stage.</summary>
    /// <param name="row">The versioned registration containing the plan.</param>
    /// <param name="plan">The approved resources and immutable destination.</param>
    /// <param name="caller">The administrator requesting completion.</param>
    /// <returns>A task that completes after the registration has been removed.</returns>
    private async Task FinishCleanupAsync(Category row, CategoryCleanup plan, SocketGuildUser caller)
    {
        var guild = Context.Guild;
        var remote = await _client.Rest.GetGuildAsync(guild.Id)
            ?? throw new InvalidOperationException("Discord could not verify the guild.");
        ulong botId = guild.CurrentUser.Id;
        var inventory = await remote.GetChannelsAsync();
        if (inventory.Any(x => x.Id == plan.SourceId) &&
            (guild.GetCategoryChannel(plan.SourceId) is not { } source || !GameRolePolicy.CanManageChannel(caller, source)))
            throw new InvalidOperationException("The original category cannot be managed.");

        if (guild.GetRole(plan.RoleId) is not null &&
            (GameRolePolicy.ResolveOwned(guild, row) is not { } original || !GameRolePolicy.CanManage(guild, caller, original)))
            throw new InvalidOperationException("The original role cannot be managed.");

        if (plan.DestinationId != 0 && !inventory.Any(x => x.Id == plan.DestinationId && x is ICategoryChannel))
            throw new InvalidOperationException("The configured archive no longer exists.");

        if (inventory.Any(x => x is INestedChannel child && child.CategoryId == plan.SourceId && !plan.Children.Contains(x.Id)))
            throw new InvalidOperationException("An unconfirmed channel was added to the source.");

        await plan.RunAsync(
            async id =>
            {
                var current = inventory.FirstOrDefault(x => x.Id == id);
                if (current is null)
                    return;

                if (plan.DestinationId != 0 && current is INestedChannel moved && moved.CategoryId == plan.DestinationId)
                {
                    plan.RequireArchivedChild(moved.CategoryId, current.PermissionOverwrites, botId);
                    return;
                }

                if (current is not INestedChannel child || child.CategoryId != plan.SourceId ||
                    guild.GetChannel(id) is not { } live || live is not INestedChannel nested ||
                    nested.CategoryId != plan.SourceId || !GameRolePolicy.CanManageChannel(caller, live))
                    throw new InvalidOperationException("A child moved or its permissions changed.");

                try
                {
                    if (plan.DestinationId == 0)
                    {
                        await live.DeleteAsync();
                    }
                    else
                    {
                        await live.ModifyAsync(properties =>
                        {
                            properties.CategoryId = plan.DestinationId;
                            properties.PermissionOverwrites = plan.ArchivePermissions(botId);
                        });
                    }
                }
                catch (HttpException error) when (error.DiscordCode == DiscordErrorCode.UnknownChannel)
                {
                    // A fresh inventory below must still confirm the source is empty.
                }
            },
            async () =>
            {
                var remaining = await remote.GetChannelsAsync();
                plan.VerifyInventory(remaining, botId, false);

                if (!remaining.Any(x => x.Id == plan.SourceId))
                    return;

                if (guild.GetCategoryChannel(plan.SourceId) is not { } parent || !GameRolePolicy.CanManageChannel(caller, parent))
                    throw new InvalidOperationException("The source category cannot be managed.");

                try
                {
                    await parent.DeleteAsync();
                }
                catch (HttpException error) when (error.DiscordCode == DiscordErrorCode.UnknownChannel)
                {
                    // Discord confirmed the parent was already removed.
                }
            },
            async () =>
            {
                try
                {
                    plan.VerifyInventory(await remote.GetChannelsAsync(), botId, true);
                    if (await remote.GetRoleAsync(plan.RoleId) is null)
                        return;

                    if (GameRolePolicy.ResolveOwned(guild, row) is not { } role || !GameRolePolicy.CanManage(guild, caller, role))
                        throw new InvalidOperationException("The original role is no longer safe to remove.");

                    await role.DeleteAsync();
                }
                catch (HttpException error) when (error.DiscordCode == DiscordErrorCode.UnknownRole)
                {
                    // Discord confirmed the role was already removed.
                }
            },
            async () =>
            {
                plan.VerifyInventory(await remote.GetChannelsAsync(), botId, true);
                await _database.DeleteAsync(row);
            });
    }
}
