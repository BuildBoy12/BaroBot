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
using Discord.Rest;

/// <summary>
/// Contains the help command.
/// </summary>
public class HelpCommand : InteractionModuleBase<SocketInteractionContext>
{
    private readonly Dictionary<IApplicationCommand, Embed> _cachedEmbeds = new();
    private List<RestGlobalCommand>? _commands;

    /// <summary>
    /// Handles execution of the help command.
    /// </summary>
    /// <param name="commandName">The command to get help for.</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation.</returns>
    [SlashCommand("help", "Displays information of a specific command")]
    public async Task Execute(string commandName = "")
    {
        await DeferAsync();

        _commands ??= await GenerateCommandCache();
        if (string.IsNullOrEmpty(commandName))
        {
            await FollowupAsync(embed: new EmbedBuilder()
                .WithTitle("Available Commands")
                .WithDescription(string.Join(Environment.NewLine, _commands.Select(command => $"{command.Name.Bold()} - {command.Description}")))
                .WithColor(Color.DarkRed)
                .Build());

            return;
        }

        IApplicationCommand? command = _commands.FirstOrDefault(command => string.Equals(command.Name, commandName, StringComparison.OrdinalIgnoreCase));
        if (command is null)
        {
            await FollowupAsync("Could not find the specified command.");
            return;
        }

        if (!_cachedEmbeds.TryGetValue(command, out Embed? embed))
        {
            embed = BuildHelpForCommand(command);
            _cachedEmbeds.Add(command, embed);
        }

        await FollowupAsync(embed: embed);
    }

    private static Embed BuildHelpForCommand(IApplicationCommand command)
    {
        return new EmbedBuilder()
            .WithTitle(command.Name.FirstCharToUpper())
            .WithDescription(command.Description + Environment.NewLine + $"\nUsages:\n{string.Join(Environment.NewLine, GetUsages(command.Options))}")
            .WithColor(Color.Red)
            .Build();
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

    private async Task<List<RestGlobalCommand>> GenerateCommandCache()
    {
        IReadOnlyCollection<RestGlobalCommand> allCommands = await Context.Client.Rest.GetGlobalApplicationCommands();
        List<RestGlobalCommand> commandList = allCommands.ToList();
        commandList.Sort((command1, command2) => string.Compare(command1.Name, command2.Name, StringComparison.OrdinalIgnoreCase));
        return commandList;
    }
}