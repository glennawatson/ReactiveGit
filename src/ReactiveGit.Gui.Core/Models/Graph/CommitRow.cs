// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using ReactiveGit.Library.Core.Model;

namespace ReactiveGit.Gui.Core.Models.Graph;

/// <summary>One row of the history list: a commit, its part of the graph and its labels.</summary>
/// <param name="Commit">The commit.</param>
/// <param name="Graph">What the graph draws next to the commit.</param>
/// <param name="Labels">The branch, tag and HEAD labels.</param>
[System.Diagnostics.DebuggerDisplay("{Commit.ShaShort,nq} {Commit.MessageShort,nq}")]
public sealed record CommitRow(GitCommit Commit, GraphRow Graph, IReadOnlyList<RefLabel> Labels)
{
    /// <summary>Builds the rows for commits listed newest first in topological order.</summary>
    /// <param name="commits">The commits.</param>
    /// <param name="remoteNames">The remote names, used to label remote branches.</param>
    /// <returns>The rows, in the same order.</returns>
    public static List<CommitRow> Build(IList<GitCommit> commits, ICollection<string> remoteNames)
    {
        ArgumentNullException.ThrowIfNull(commits);
        ArgumentNullException.ThrowIfNull(remoteNames);

        var graph = CommitGraphLayout.Build(commits, static commit => commit.Sha, static commit => commit.Parents);
        List<CommitRow> rows = [with(commits.Count)];
        for (var i = 0; i < commits.Count; i++)
        {
            rows.Add(new(commits[i], graph[i], RefLabel.Parse(commits[i].References, remoteNames)));
        }

        return rows;
    }
}
