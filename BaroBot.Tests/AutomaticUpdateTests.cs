// -----------------------------------------------------------------------
// <copyright file="AutomaticUpdateTests.cs" company="Build">
// Copyright (c) Build. All rights reserved.
// Licensed under the MIT license.
// </copyright>
// -----------------------------------------------------------------------

namespace BaroBot.Tests;

using BaroBot.GameServerControl;
using Xunit;

/// <summary>Checks private Steam update controls and validation of host status data.</summary>
public sealed class AutomaticUpdateTests
{
    private const string Schedule = """
        {"code":"autoupdate","automation":{
            "mode":"paused","phase":"failed","checked":1800000000,"local":12,"remote":13,
            "interval":30,"window":"23:00-02:00","timezone":"America/New_York","restart":false,
            "branch":"preview-2.1","output":"private log text"
        }}
        """;

    /// <summary>Checks that build and maintenance information can be displayed without leaking raw diagnostics.</summary>
    [Fact]
    public void OnlyExpectedScheduleValuesAreRendered()
    {
        string result = GameProtocol.Describe(Schedule);
        Assert.Contains("paused", result);
        Assert.Contains("local 12, Steam 13", result);
        Assert.Contains("preview-2.1", result);
        Assert.Contains("America/New_York", result);
        Assert.Contains("stopped servers only", result);
        Assert.DoesNotContain("private log text", result);
        Assert.Equal(GameProtocol.Unknown, GameProtocol.Describe(Schedule.Replace("preview-2.1", "@everyone")));
        Assert.Equal(GameProtocol.Unknown, GameProtocol.Describe(Schedule.Replace("failed", "private data")));
        Assert.Equal(GameProtocol.Unknown, GameProtocol.Describe(Schedule.Replace("America/New_York", "bad timezone")));
    }

    /// <summary>Verifies that manual controls cannot enable unsupported games or bypass host opt-in.</summary>
    [Fact]
    public void HostPolicyIsReportedToOperators()
    {
        const string disabled = """{"code":"autoupdate","automation":{"mode":"disabled"}}""";
        Assert.Contains("disabled by the host", GameProtocol.Describe(disabled));
        Assert.Contains("does not support", GameProtocol.Describe(disabled.Replace("disabled", "unsupported")));
    }

    /// <summary>Verifies that schedule operations use the slot's existing lifecycle permissions.</summary>
    /// <param name="operation">The wire operation requested by the Discord command.</param>
    [Theory]
    [InlineData("autoupdate")]
    [InlineData("pauseupdates")]
    [InlineData("resumeupdates")]
    public void ScheduleAccessRequiresTheRightOperatorGuildAndSlot(string operation)
    {
        string root = Path.GetPathRoot(AppContext.BaseDirectory)!;
        var target = new GameTarget(1, "lab", "10.0.0.9", 22, Path.Join(root, "key"), Path.Join(root, "hosts"), [2], []);
        var fleet = new GameFleet([target]);
        Assert.NotNull(fleet.Resolve(1, 2, "lab", operation));
        Assert.Null(fleet.Resolve(2, 2, "lab", operation));
        Assert.Null(fleet.Resolve(1, 3, "lab", operation));
        Assert.Null(fleet.Resolve(1, 2, "other", operation));
    }
}
