// -----------------------------------------------------------------------
// <copyright file="ServerCommand.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.GameServerControl.GameServerCommands;

using Discord;
using Discord.Interactions;

/// <summary>Provides private, guild-scoped game server controls to explicitly authorized operators.</summary>
/// <param name="fleet">The host inventory and operation dispatcher.</param>
[RequireContext(ContextType.Guild)]
[DefaultMemberPermissions(GuildPermission.ManageGuild)]
[Group("server", "Control private game server instances")]
public sealed class ServerCommand(GameFleet fleet) : InteractionModuleBase<SocketInteractionContext>
{
    /// <summary>Lists only aliases assigned to the requesting operator in the current guild.</summary>
    /// <returns>A task that sends the private server list.</returns>
    [SlashCommand("list", "List your available game servers")]
    public Task ListAsync() =>
        RespondAsync(fleet.List(Context.Guild.Id, Context.User.Id), ephemeral: true, allowedMentions: AllowedMentions.None);

    /// <summary>Reads the process state, uptime and outcome of the last operation.</summary>
    /// <param name="name">The configured server alias.</param>
    /// <returns>A task that reports the current host state privately.</returns>
    [SlashCommand("status", "Show installation state, process uptime and the last operation")]
    public Task StatusAsync(string name) => RunAsync(name, "status");

    /// <summary>Checks, pauses or resumes the update schedule permitted by the host.</summary>
    /// <param name="name">The configured server alias.</param>
    /// <param name="mode">The requested schedule operation. The default reads the schedule without changing it.</param>
    /// <returns>A task that reports the private schedule and last check result.</returns>
    [SlashCommand("autoupdate", "Check, pause or resume automatic game updates")]
    public Task AutoUpdateAsync(
        string name,
        [Summary("mode", "Read the schedule or change its pause state"), Choice("Status", "status"), Choice("Pause", "pause"), Choice("Resume", "resume")] string mode = "status") =>
        mode switch
        {
            "status" => RunAsync(name, "autoupdate"),
            "pause" => RunAsync(name, "pauseupdates"),
            "resume" => RunAsync(name, "resumeupdates"),
            _ => RespondAsync("Choose status, pause or resume.", ephemeral: true),
        };

    /// <summary>Lists the Steam branches the host administrator approved for this slot.</summary>
    /// <param name="name">The configured server alias.</param>
    /// <returns>A task that privately reports the installed, default and allowed branches.</returns>
    [SlashCommand("branches", "List the Steam branches allowed for this server")]
    public Task BranchesAsync(string name) => RunAsync(name, "branches");

    /// <summary>Installs and starts a server in an unused, preconfigured slot.</summary>
    /// <param name="name">The configured server alias.</param>
    /// <param name="branch">An approved Steam branch, or an empty string to use the host default.</param>
    /// <returns>A task that acknowledges the installation request.</returns>
    [SlashCommand("create", "Install and start a new instance in a configured slot")]
    public Task CreateAsync(
        string name,
        [Summary("branch", "Optional Steam branch from /server branches. Defaults to the host setting")] string branch = "") =>
        RunAsync(name, "create", branch: branch);

    /// <summary>Starts an existing instance using its active release.</summary>
    /// <param name="name">The configured server alias.</param>
    /// <returns>A task that acknowledges the start request.</returns>
    [SlashCommand("start", "Start an installed game server")]
    public Task StartAsync(string name) => RunAsync(name, "start");

    /// <summary>Requests a graceful game shutdown.</summary>
    /// <param name="name">The configured server alias.</param>
    /// <returns>A task that acknowledges the shutdown request.</returns>
    [SlashCommand("stop", "Ask a running game server to shut down gracefully")]
    public Task StopAsync(string name) => RunAsync(name, "stop");

    /// <summary>Restarts the server after a successful graceful shutdown.</summary>
    /// <param name="name">The configured server alias.</param>
    /// <returns>A task that acknowledges the restart request.</returns>
    [SlashCommand("restart", "Restart the running instance without updating")]
    public Task RestartAsync(string name) => RunAsync(name, "restart");

    /// <summary>Stages a new release and resumes the instance if it was running.</summary>
    /// <param name="name">The configured server alias.</param>
    /// <param name="confirm">The same alias typed again to confirm downtime.</param>
    /// <param name="branch">An approved Steam branch, or an empty string to keep the installed branch.</param>
    /// <returns>A task that reports a confirmation failure or acknowledges the update.</returns>
    [SlashCommand("update", "Install the configured release and resume a previously running server")]
    public Task UpdateAsync(
        string name,
        string confirm,
        [Summary("branch", "Optional Steam branch from /server branches. Omit to keep the current branch")] string branch = "") =>
        name == confirm
            ? RunAsync(name, "update", branch: branch)
            : RespondAsync("Repeat the server name in confirm to approve downtime.", ephemeral: true);

    /// <summary>Sends one line to the selected game console without publishing its output.</summary>
    /// <param name="name">The configured server alias.</param>
    /// <param name="command">A game console command without credentials or control characters.</param>
    /// <returns>A task that acknowledges the submission privately.</returns>
    [SlashCommand("console", "Send one game console line through Discord. Never include secrets")]
    public Task ConsoleAsync(string name, string command) => RunAsync(name, "console", command);

    /// <summary>Defers the interaction and sends one authenticated operation to the host.</summary>
    /// <param name="name">The configured server alias.</param>
    /// <param name="action">The fixed operation selected by the slash command.</param>
    /// <param name="command">The console line, empty for lifecycle operations.</param>
    /// <param name="branch">An optional Steam branch for an installation or update.</param>
    /// <returns>A task that sends the private result with mentions disabled.</returns>
    private async Task RunAsync(string name, string action, string command = "", string branch = "")
    {
        await DeferAsync(ephemeral: true);
        var result = await fleet.SubmitAsync(Context.Guild.Id, Context.User.Id, Context.Interaction.Id, name, action, command, branch);
        await FollowupAsync(result, ephemeral: true, allowedMentions: AllowedMentions.None);
    }
}
