// -----------------------------------------------------------------------
// <copyright file="HelpCommand.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Commands;

using BaroBot.API;
using Discord;
using Discord.Interactions;
using Discord.WebSocket;

/// <summary>
/// Contains the help command.
/// </summary>
public class HelpCommand : InteractionModuleBase<SocketInteractionContext>
{
    /// <summary>
    /// Handles execution of the help command.
    /// </summary>
    /// <param name="commandName">The command to get help for.</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation.</returns>
    [SlashCommand("help", "Displays information of a specific command")]
    public async Task Execute(string commandName = "")
    {
        await DeferAsync();
        if (string.IsNullOrEmpty(commandName))
        {
            await FollowupAsync(embed: await BaseHelpMessage());
            return;
        }

        IReadOnlyCollection<SocketApplicationCommand> allCommands = await Context.Client.GetGlobalApplicationCommandsAsync();
        SocketApplicationCommand? command = allCommands.FirstOrDefault(command => string.Equals(command.Name, commandName, StringComparison.OrdinalIgnoreCase));
        if (command is null)
        {
            await FollowupAsync("Could not find the specified command.");
            return;
        }

        await FollowupAsync(embed: new EmbedBuilder()
            .WithTitle(command.Name.FirstCharToUpper())
            .WithDescription(command.Description + Environment.NewLine + $"\nUsages:\n{string.Join(Environment.NewLine, GetUsages(command.Options))}")
            .WithColor(Color.Red)
            .Build());
    }

    private static IEnumerable<string> GetUsages(IEnumerable<IApplicationCommandOption> options)
    {
        if (options is null)
            throw new ArgumentNullException(nameof(options));

        foreach (IApplicationCommandOption option in options)
        {
            string name = option.Type is ApplicationCommandOptionType.SubCommand or ApplicationCommandOptionType.SubCommandGroup
                ? option.Name
                : option.IsRequired.HasValue && option.IsRequired.Value
                    ? $"<{option.Name}>"
                    : $"[{option.Name}]";

            if (option.Options.Count == 0)
            {
                yield return name;
                continue;
            }

            yield return $"{name} {string.Join(' ', GetUsages(option.Options))}";
        }
    }

    private async Task<Embed> BaseHelpMessage()
    {
        List<SocketApplicationCommand> commands = new List<SocketApplicationCommand>();
        commands.AddRange(await Context.Client.GetGlobalApplicationCommandsAsync());

        if (Context.Guild is not null)
            commands.AddRange(await Context.Guild.GetApplicationCommandsAsync());

        commands.Sort((command1, command2) => string.Compare(command1.Name, command2.Name, StringComparison.OrdinalIgnoreCase));

        return new EmbedBuilder()
            .WithTitle("Available Commands")
            .WithDescription(string.Join(Environment.NewLine, commands.Select(command => $"{command.Name.Bold()} - {command.Description}")))
            .WithColor(Color.DarkRed)
            .Build();
    }
}