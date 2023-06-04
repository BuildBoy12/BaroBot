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
using BaroBot.Database.Models;
using Discord.Interactions;
using Discord.WebSocket;

public partial class CategoryCommand
{
    private static Regex domainRegex = MyRegex();

    /// <summary>
    /// Removes a category that matches the supplied name.
    /// </summary>
    /// <param name="socketCategory">The category to assign the ip to..</param>
    /// <param name="connectionString">The IP or domain to set for the category.</param>
    /// <param name="resolveDomain">If saved as a domain, whether it should be resolved when it is queried.</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation.</returns>
    [SlashCommand("ip", "Sets the ip for the category")]
    public async Task Ip(
        SocketCategoryChannel socketCategory,
        [Summary("connection-string", "The IP or domain to set for the category.")]
        string connectionString,
        [Summary("resolve-domain", "If saved as a domain, whether it should be resolved when it is queried.")]
        bool resolveDomain = false)
    {
        Category? category = categoryCollection.Get(socketCategory, Context.Guild);
        if (category == null)
        {
            await RespondAsync("That category is not registered!");
            return;
        }

        Category.Ip ip;
        try
        {
            IPAddress[] addresses = await Dns.GetHostAddressesAsync(connectionString);
            ip = new Category.Ip(addresses[0].ToString(), domainRegex.IsMatch(connectionString) ? connectionString : null, resolveDomain);
        }
        catch (SocketException)
        {
            await RespondAsync("Unable to verify the given address.", ephemeral: true);
            return;
        }

        category.ServerIp = ip;
        categoryCollection.Upsert(category);
        await RespondAsync($"Set {ip} as the connection to this categories server.", ephemeral: true);
    }

    [GeneratedRegex("^((?!-)[A-Za-z0-9-]{1,63}(?<!-)\\.)+[A-Za-z]{2,6}$", RegexOptions.Compiled)]
    private static partial Regex MyRegex();
}