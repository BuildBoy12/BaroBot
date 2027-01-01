// -----------------------------------------------------------------------
// <copyright file="HelpCommand.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Commands;

using BaroBot.API;
using BaroBot.Services;
using Discord;
using Discord.Interactions;

/// <summary>
/// Contains the help command.
/// </summary>
/// <param name="catalog">The commands registered globally or in the configured test guild.</param>
public class HelpCommand(CommandCatalog catalog) : InteractionModuleBase<SocketInteractionContext>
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

        var commands = catalog.For(Context.Guild?.Id);
        if (commands is null || commands.Count == 0)
        {
            await FollowupAsync("No commands are registered here yet. Try again shortly.");
            return;
        }

        if (string.IsNullOrEmpty(commandName))
        {
            await FollowupAsync(embed: new EmbedBuilder()
                .WithTitle("Available Commands")
                .WithDescription(string.Join(Environment.NewLine, commands.Select(command => $"{command.Name.Bold()} - {command.Description}")))
                .WithColor(Color.DarkRed)
                .Build());

            return;
        }

        IApplicationCommand? command = commands.FirstOrDefault(command => string.Equals(command.Name, commandName, StringComparison.OrdinalIgnoreCase));
        if (command is null)
        {
            await FollowupAsync("Could not find the specified command.");
            return;
        }

        await FollowupAsync(embed: BuildHelpForCommand(command));
    }

    /// <summary>
    /// Builds a help embed for a registered command.
    /// </summary>
    /// <param name="command">The command whose description and options to display.</param>
    /// <returns>An embed containing the command name, description and usage examples.</returns>
    private static Embed BuildHelpForCommand(IApplicationCommand command)
    {
        return new EmbedBuilder()
            .WithTitle(command.Name.FirstCharToUpper())
            .WithDescription(command.Description + Environment.NewLine + $"\nUsages:\n{string.Join(Environment.NewLine, GetUsages(command.Options))}")
            .WithColor(Color.Red)
            .Build();
    }

    /// <summary>
    /// Formats nested subcommands and distinguishes required arguments from optional arguments.
    /// </summary>
    /// <param name="options">The options at the current level, or <see langword="null"/> when absent.</param>
    /// <returns>Usage fragments in registration order, with nested options appended to their parent.</returns>
    private static IEnumerable<string> GetUsages(IEnumerable<IApplicationCommandOption>? options)
    {
        if (options is null)
            yield break;

        foreach (IApplicationCommandOption option in options)
        {
            string name = option.Type is ApplicationCommandOptionType.SubCommand or ApplicationCommandOptionType.SubCommandGroup
                ? option.Name
                : option.IsRequired.HasValue && option.IsRequired.Value
                    ? $"<{option.Name}>"
                    : $"[{option.Name}]";

            if (option.Options is not { Count: > 0 })
            {
                yield return name;
                continue;
            }

            yield return $"{name} {string.Join(' ', GetUsages(option.Options))}";
        }
    }
}
