// -----------------------------------------------------------------------
// <copyright file="GameFleetTests.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Tests;

using BaroBot.GameServerControl;
using Xunit;

/// <summary>Tests authorization, transport boundaries and private game host responses.</summary>
public sealed class GameFleetTests
{
    /// <summary>Checks that knowing an alias confers no access across guilds or users.</summary>
    [Fact]
    public void OperatorAccessIsScopedToOneGuildAndServer()
    {
        var fleet = new GameFleet([Target()]);
        Assert.NotNull(fleet.Resolve(1, 2, "lab", "start"));
        Assert.NotNull(fleet.Resolve(1, 2, "lab", "console"));
        Assert.Null(fleet.Resolve(1, 3, "lab", "console"));
        Assert.NotNull(fleet.Resolve(1, 3, "lab", "update"));
        Assert.Null(fleet.Resolve(2, 2, "lab", "start"));
        Assert.Null(fleet.Resolve(1, 4, "lab", "start"));
        Assert.Null(fleet.Resolve(1, 2, "other", "status"));
        Assert.Null(fleet.Resolve(1, 2, "lab", "shell"));
        Assert.Equal("lab", fleet.List(1, 2));
        Assert.Equal("No game servers are available to you here.", fleet.List(1, 4));
        Assert.Equal("No game servers are available to you here.", fleet.List(2, 2));
    }

    /// <summary>Rejects nonprivate addresses, ambiguous aliases and mismatched console grants.</summary>
    [Fact]
    public void UnsafeInventoriesAreRejected()
    {
        var target = Target();
        Assert.Throws<InvalidDataException>(() => new GameFleet([target with { Address = "203.0.113.2" }]));
        Assert.Throws<InvalidDataException>(() => new GameFleet([target with { ConsoleUsers = [5] }]));
        Assert.Throws<InvalidDataException>(() => new GameFleet([target, target]));
    }

    /// <summary>Verifies single-line terminal input restrictions and the UTF-8 byte limit.</summary>
    [Fact]
    public void OnlySingleGameConsoleLinesAreAllowed()
    {
        Assert.True(GameFleet.ValidCommand("say Hello world!"));
        Assert.True(GameFleet.ValidCommand(new string('é', 256)));
        Assert.False(GameFleet.ValidCommand(new string('é', 257)));
        Assert.False(GameFleet.ValidCommand("list\rstop"));
        Assert.False(GameFleet.ValidCommand("list\nstop"));
        Assert.False(GameFleet.ValidCommand("\u001b[A"));
        Assert.False(GameFleet.ValidCommand("  "));
    }

    /// <summary>Verifies the transport cannot acquire a shell command argument or learn a new host key.</summary>
    [Fact]
    public void SshUsesPinnedKeysAndNoRemoteCommand()
    {
        var start = GameConnection.Build(Target());
        Assert.False(start.UseShellExecute);
        Assert.Contains("StrictHostKeyChecking=yes", start.ArgumentList);
        Assert.Contains("IdentityAgent=none", start.ArgumentList);
        Assert.Equal("barolink@10.0.0.9", start.ArgumentList.Last());
    }

    /// <summary>Verifies that untrusted host fields are never echoed into Discord.</summary>
    [Fact]
    public void HostOutputIsRestrictedToKnownValues()
    {
        const string status = """{"code":"status","game":"scpsl","installed":true,"running":true,"seconds":62,"action":"console","result":"sent","binding":"bound","stdout":"private chat"}""";
        Assert.Contains("1m 2s", GameConnection.Describe(status));
        Assert.DoesNotContain("private chat", GameConnection.Describe(status));
        Assert.DoesNotContain("@everyone", GameConnection.Describe(status.Replace("sent", "@everyone")));
    }

    /// <summary>Creates a private example destination without loading keys or starting a process.</summary>
    /// <returns>An instance with two operators and a single console user.</returns>
    private static GameTarget Target() =>
        new(1, "lab", "10.0.0.9", 22, Path.Join(Path.GetPathRoot(AppContext.BaseDirectory), "identity"), Path.Join(Path.GetPathRoot(AppContext.BaseDirectory), "known_hosts"), [2, 3], [2]);
}
