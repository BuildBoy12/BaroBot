// -----------------------------------------------------------------------
// <copyright file="GameProtocolTests.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Tests;

using System.Text.Json;
using BaroBot.GameServerControl;
using Xunit;

/// <summary>Exercises branch selection, backward compatibility and provider-independent status formatting.</summary>
public sealed class GameProtocolTests
{
    /// <summary>Checks that only one bounded Steam branch token can be sent.</summary>
    [Fact]
    public void BranchNamesAreSingleTokens()
    {
        Assert.True(GameProtocol.ValidBranch("public"));
        Assert.True(GameProtocol.ValidBranch("preview-2.1_test"));
        Assert.False(GameProtocol.ValidBranch("+quit"));
        Assert.False(GameProtocol.ValidBranch("beta -beta other"));
        Assert.False(GameProtocol.ValidBranch("public\n"));
        Assert.False(GameProtocol.ValidBranch(new string('x', 49)));
    }

    /// <summary>Verifies that branchless operations still use the original six-field protocol.</summary>
    [Fact]
    public void OmittedBranchesStayOmitted()
    {
        using var oldPacket = JsonDocument.Parse(GameProtocol.Encode(1, 2, 3, "lab", "update", string.Empty, string.Empty));
        using var selected = JsonDocument.Parse(GameProtocol.Encode(1, 2, 3, "lab", "create", string.Empty, "preview-2.1"));
        Assert.False(oldPacket.RootElement.TryGetProperty("branch", out _));
        Assert.Equal("preview-2.1", selected.RootElement.GetProperty("branch").GetString());
    }

    /// <summary>Checks the privacy and validation rules for the per-slot branch list.</summary>
    [Fact]
    public void OnlyValidatedBranchNamesAreShown()
    {
        const string packet = """{"code":"branches","branches":["public","preview"],"default":"public","branch":"preview","log":"private"}""";
        string result = GameProtocol.Describe(packet);
        Assert.Contains("preview", result);
        Assert.DoesNotContain("private", result);
        Assert.Equal(GameProtocol.Unknown, GameProtocol.Describe(packet.Replace("preview", "@everyone")));
    }

    /// <summary>Checks that a new host provider can report its status without a bot-side game registry.</summary>
    [Fact]
    public void NewProvidersUseTheSameStatusProtocol()
    {
        const string packet = """{"code":"status","game":"new-game","title":"Example Game","branch":"public","action":"update","result":"completed","seconds":42,"running":true,"binding":"bound","installed":true}""";
        string result = GameProtocol.Describe(packet);
        Assert.Contains("Example Game", result);
        Assert.Contains("public", result);
        Assert.Equal(GameProtocol.Unknown, GameProtocol.Describe(packet.Replace("Example Game", "@everyone")));
    }

    /// <summary>Checks that branch queries have the same server and operator boundaries as lifecycle operations.</summary>
    [Fact]
    public void BranchDiscoveryRequiresSlotAccess()
    {
        string root = Path.GetPathRoot(AppContext.BaseDirectory)!;
        var target = new GameTarget(1, "lab", "10.0.0.9", 22, Path.Join(root, "key"), Path.Join(root, "hosts"), [2], []);
        var fleet = new GameFleet([target]);
        Assert.NotNull(fleet.Resolve(1, 2, "lab", "branches"));
        Assert.Null(fleet.Resolve(1, 3, "lab", "branches"));
        Assert.Null(fleet.Resolve(2, 2, "lab", "branches"));
        Assert.Null(fleet.Resolve(1, 2, "other", "branches"));
    }
}
