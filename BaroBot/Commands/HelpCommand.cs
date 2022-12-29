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
    /// <param name="commandName">The name of the command to get help for. Null or empty strings will execute the base help message.</param>
    /// <returns>>A <see cref="Task"/> representing the asynchronous operation.</returns>
    [SlashCommand("help", "Displays available commands")]
    public async Task Execute(string commandName = "")
    {
        if (string.IsNullOrEmpty(commandName))
        {
            await RespondAsync(embed: await BaseHelpMessage());
            return;
        }

        List<SocketApplicationCommand?> commands = new();
        commands.AddRange(await Context.Client.GetGlobalApplicationCommandsAsync());

        if (Context.Guild is not null)
            commands.AddRange(await Context.Guild.GetApplicationCommandsAsync());

        SocketApplicationCommand? commandInfo = commands.FirstOrDefault(applicationCommand => string.Equals(applicationCommand?.Name, commandName, StringComparison.OrdinalIgnoreCase));
        if (commandInfo is null)
        {
            await RespondAsync("Could not find the specified command.");
            return;
        }

        await RespondAsync(embed: HelpMessage(commandInfo));
    }

    private static Embed HelpMessage(SocketApplicationCommand applicationCommand)
    {
        return new EmbedBuilder()
            .WithTitle(applicationCommand.Name.FirstCharToUpper())
            .WithDescription(applicationCommand.Description + Environment.NewLine + $"\nUsages:\n{string.Join(Environment.NewLine, GetUsages(applicationCommand.Options))}")
            .WithColor(Color.Red)
            .Build();
    }

    private static IEnumerable<string> GetUsages(IEnumerable<SocketApplicationCommandOption> options)
    {
        if (options is null)
            throw new ArgumentNullException(nameof(options));

        foreach (SocketApplicationCommandOption option in options)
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