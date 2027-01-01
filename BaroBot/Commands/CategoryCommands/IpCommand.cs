// -----------------------------------------------------------------------
// <copyright file="IpCommand.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Commands.CategoryCommands;

using System.Net;
using System.Net.Sockets;
using System.Text.RegularExpressions;
using BaroBot.Database.Domain;
using BaroBot.Services;
using Discord.Interactions;
using Discord.WebSocket;

public partial class CategoryCommand
{
    private static readonly Regex DomainRegex = CompiledDomainRegex();

    /// <summary>
    /// Sets a category connection address.
    /// </summary>
    /// <param name="socketCategory">The category whose server address to update.</param>
    /// <param name="connectionString">The IP or domain to set for the category.</param>
    /// <param name="resolveOnQuery">Whether it should be resolved when it is queried.</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation.</returns>
    [SlashCommand("ip", "Sets the ip for the category")]
    public async Task Ip(
        SocketCategoryChannel socketCategory,
        [Summary("connection-string", "The IP or domain to set for the category.")]
        string connectionString,
        [Summary("resolve-on-query", "Whether it should be resolved when it is queried.")]
        bool resolveOnQuery = false)
    {
        await DeferAsync(ephemeral: true);
        Category? category = await GetCategory(socketCategory, Context.Guild);
        if (category == null)
        {
            await FollowupAsync("That category is not registered!", ephemeral: true);
            return;
        }

        string ip;
        try
        {
            IPAddress[] addresses = await Dns.GetHostAddressesAsync(connectionString);
            if (addresses.Length == 0)
            {
                await FollowupAsync("The host has no addresses.", ephemeral: true);
                return;
            }

            ip = DomainRegex.IsMatch(connectionString) ? connectionString : addresses[0].ToString();
        }
        catch (SocketException)
        {
            await FollowupAsync("Unable to verify the given address.", ephemeral: true);
            return;
        }

        using var lease = await DiscordCreation.EnterGuildAsync(Context.Guild.Id);
        var updated = await _database.SetAddressAsync(category, ip, resolveOnQuery);
        await FollowupAsync(
            updated is null
                ? "This registration was removed or is being cleaned up."
                : $"Set the server address to {ip}.",
            ephemeral: true);
    }

    /// <summary>
    /// Matches the domain name format accepted for a category server.
    /// </summary>
    /// <returns>The generated regular expression for dotted domain names.</returns>
    [GeneratedRegex("^((?!-)[A-Za-z0-9-]{1,63}(?<!-)\\.)+[A-Za-z]{2,6}$", RegexOptions.Compiled)]
    private static partial Regex CompiledDomainRegex();
}
