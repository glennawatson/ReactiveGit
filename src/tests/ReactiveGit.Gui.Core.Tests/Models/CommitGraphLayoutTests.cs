// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Runtime.CompilerServices;
using ReactiveGit.Gui.Core.Models.Graph;

namespace ReactiveGit.Gui.Core.Tests.Models;

/// <summary>Tests for <see cref="CommitGraphLayout"/>.</summary>
[DebuggerDisplay(nameof(CommitGraphLayoutTests))]
public class CommitGraphLayoutTests
{
    /// <summary>The width of a graph with one side branch.</summary>
    private const int TwoLanes = 2;

    /// <summary>Verifies that a straight history stays in the first lane.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Build_LinearHistory_UsesOneLane()
    {
        var rows = Layout(("c", ["b"]), ("b", ["a"]), ("a", []));

        foreach (var row in rows)
        {
            await Assert.That(row.NodeLane).IsEqualTo(0);
            await Assert.That(row.LaneCount).IsEqualTo(1);
            await Assert.That(row.IsMerge).IsFalse();
        }

        // The root commit has a line above it and nothing below it.
        await Assert.That(rows[2].Edges.Count).IsEqualTo(1);
        await Assert.That(rows[2].Edges[0].IsUpper).IsTrue();
    }

    /// <summary>Verifies that a merge opens a second lane that closes again at the fork point.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Build_MergeOfSideBranch_OpensAndClosesSecondLane()
    {
        // m merges f into the main line; f and b both come from a.
        var rows = Layout(("m", ["b", "f"]), ("f", ["a"]), ("b", ["a"]), ("a", []));

        await Assert.That(rows[0].IsMerge).IsTrue();
        await Assert.That(rows[0].LaneCount).IsEqualTo(TwoLanes);
        await Assert.That(rows[1].NodeLane).IsEqualTo(1);
        await Assert.That(rows[2].NodeLane).IsEqualTo(0);

        // Below b, the side lane folds back into the main lane, so a sits in the first lane and the graph narrows.
        await Assert.That(rows[2].Edges).Contains(static edge => !edge.IsUpper && edge.FromLane == 1 && edge.ToLane == 0);
        await Assert.That(rows[3].NodeLane).IsEqualTo(0);
        await Assert.That(rows[3].LaneCount).IsEqualTo(1);
    }

    /// <summary>Verifies that a side lane keeps its colour from start to end.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Build_SideBranch_KeepsOneColour()
    {
        var rows = Layout(("m", ["b", "f"]), ("f", ["a"]), ("b", ["a"]), ("a", []));

        await Assert.That(rows[1].NodeColorIndex).IsNotEqualTo(rows[0].NodeColorIndex);
        await Assert.That(rows[2].Edges).Contains(edge => edge.FromLane == 1 && edge.ColorIndex == rows[1].NodeColorIndex);
    }

    /// <summary>Verifies that two branch tips with no shared child each get a lane.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Build_TwoTips_GivesEachTipALane()
    {
        var rows = Layout(("x", ["a"]), ("y", ["a"]), ("a", []));

        await Assert.That(rows[0].NodeLane).IsEqualTo(0);
        await Assert.That(rows[1].NodeLane).IsEqualTo(1);
        await Assert.That(rows[2].NodeLane).IsEqualTo(0);
    }

    /// <summary>Lays out commits given as SHA and parent pairs.</summary>
    /// <param name="commits">The commits, newest first.</param>
    /// <returns>The rows.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static IReadOnlyList<GraphRow> Layout(params (string Sha, string[] Parents)[] commits) =>
        CommitGraphLayout.Build(commits, static commit => commit.Sha, static commit => commit.Parents);
}
