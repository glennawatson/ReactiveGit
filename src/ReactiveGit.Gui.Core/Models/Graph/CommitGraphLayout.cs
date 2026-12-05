// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace ReactiveGit.Gui.Core.Models.Graph;

/// <summary>
/// Works out the lanes of a commit graph in one pass over the commits. Each lane holds the SHA of the commit it is
/// waiting for, so each row costs time in proportion to the number of open lanes, not the number of commits.
/// </summary>
public static class CommitGraphLayout
{
    /// <summary>Lays out commits listed children before parents, as <c>git log --topo-order</c> lists them.</summary>
    /// <typeparam name="T">The commit type.</typeparam>
    /// <param name="commits">The commits, newest first.</param>
    /// <param name="sha">Reads the SHA of a commit.</param>
    /// <param name="parents">Reads the parent SHAs of a commit, first parent first.</param>
    /// <returns>One row for each commit, in the same order.</returns>
    public static IReadOnlyList<GraphRow> Build<T>(IList<T> commits, Func<T, string> sha, Func<T, IReadOnlyList<string>> parents)
    {
        ArgumentNullException.ThrowIfNull(commits);
        ArgumentNullException.ThrowIfNull(sha);
        ArgumentNullException.ThrowIfNull(parents);

        var state = new LaneState();
        var rows = new GraphRow[commits.Count];
        for (var i = 0; i < commits.Count; i++)
        {
            rows[i] = state.AddCommit(sha(commits[i]), parents(commits[i]));
        }

        return rows;
    }

    /// <summary>The open lanes while the commits are walked.</summary>
    private sealed class LaneState
    {
        /// <summary>The SHA each lane is waiting for, or <see langword="null"/> for a free lane.</summary>
        private readonly List<string?> _lanes = [];

        /// <summary>The colour of each lane.</summary>
        private readonly List<int> _colors = [];

        /// <summary>The lanes that pass straight through the current row.</summary>
        private readonly List<int> _passing = [];

        /// <summary>The colour given to the next new lane.</summary>
        private int _nextColor;

        /// <summary>Adds the row for one commit and moves the lanes on to its parents.</summary>
        /// <param name="sha">The commit SHA.</param>
        /// <param name="parents">The parent SHAs.</param>
        /// <returns>The row.</returns>
        internal GraphRow AddCommit(string sha, IReadOnlyList<string> parents)
        {
            List<GraphEdge> edges = [];
            var nodeLane = IndexOf(sha);
            var hasLineAbove = nodeLane >= 0;
            if (!hasLineAbove)
            {
                nodeLane = Allocate(sha);
            }

            var nodeColor = _colors[nodeLane];
            AddUpperEdges(sha, nodeLane, hasLineAbove, edges);
            AddParentEdges(parents, nodeLane, nodeColor, edges);
            foreach (var lane in _passing)
            {
                edges.Add(new(lane, lane, IsUpper: false, _colors[lane]));
            }

            var width = nodeLane + 1;
            foreach (var edge in edges)
            {
                width = Math.Max(width, Math.Max(edge.FromLane, edge.ToLane) + 1);
            }

            TrimFreeLanes();
            return new(nodeLane, nodeColor, width, parents.Count > 1, edges);
        }

        /// <summary>Adds the lines in the top half: lanes that pass by, and lanes that end at this commit.</summary>
        /// <param name="sha">The commit SHA.</param>
        /// <param name="nodeLane">The commit's lane.</param>
        /// <param name="hasLineAbove">Whether a child above leads into the commit's lane.</param>
        /// <param name="edges">Receives the edges.</param>
        private void AddUpperEdges(string sha, int nodeLane, bool hasLineAbove, List<GraphEdge> edges)
        {
            _passing.Clear();
            for (var lane = 0; lane < _lanes.Count; lane++)
            {
                if (_lanes[lane] is not { } waitingFor)
                {
                    continue;
                }

                if (!string.Equals(waitingFor, sha, StringComparison.Ordinal))
                {
                    _passing.Add(lane);
                    edges.Add(new(lane, lane, IsUpper: true, _colors[lane]));
                    continue;
                }

                // Several children can wait for the same parent. Their lanes all join at the parent's dot.
                if (lane != nodeLane || hasLineAbove)
                {
                    edges.Add(new(lane, nodeLane, IsUpper: true, _colors[lane]));
                }

                if (lane != nodeLane)
                {
                    _lanes[lane] = null;
                }
            }
        }

        /// <summary>Points the commit's lane at its first parent and opens or joins lanes for the other parents.</summary>
        /// <param name="parents">The parent SHAs.</param>
        /// <param name="nodeLane">The commit's lane.</param>
        /// <param name="nodeColor">The commit's colour.</param>
        /// <param name="edges">Receives the edges.</param>
        private void AddParentEdges(IReadOnlyList<string> parents, int nodeLane, int nodeColor, List<GraphEdge> edges)
        {
            if (parents.Count == 0)
            {
                _lanes[nodeLane] = null;
                return;
            }

            // When another lane already waits for the first parent, the two lines join in whichever lane is further
            // left, so the main line stays put instead of drifting right each time a branch joins it.
            var firstParentLane = IndexOf(parents[0]);
            if (firstParentLane >= 0 && firstParentLane < nodeLane)
            {
                _lanes[nodeLane] = null;
                edges.Add(new(nodeLane, firstParentLane, IsUpper: false, _colors[firstParentLane]));
            }
            else if (firstParentLane > nodeLane)
            {
                _lanes[nodeLane] = parents[0];
                _lanes[firstParentLane] = null;
                _ = _passing.Remove(firstParentLane);
                edges.Add(new(nodeLane, nodeLane, IsUpper: false, nodeColor));
                edges.Add(new(firstParentLane, nodeLane, IsUpper: false, _colors[firstParentLane]));
            }
            else
            {
                _lanes[nodeLane] = parents[0];
                edges.Add(new(nodeLane, nodeLane, IsUpper: false, nodeColor));
            }

            for (var i = 1; i < parents.Count; i++)
            {
                var lane = IndexOf(parents[i]);
                if (lane < 0)
                {
                    lane = Allocate(parents[i]);
                }

                edges.Add(new(nodeLane, lane, IsUpper: false, _colors[lane]));
            }
        }

        /// <summary>Finds the lane waiting for a SHA.</summary>
        /// <param name="sha">The SHA.</param>
        /// <returns>The lane, or -1.</returns>
        private int IndexOf(string sha)
        {
            for (var lane = 0; lane < _lanes.Count; lane++)
            {
                if (string.Equals(_lanes[lane], sha, StringComparison.Ordinal))
                {
                    return lane;
                }
            }

            return -1;
        }

        /// <summary>Opens a lane for a SHA in the first free slot, with a new colour.</summary>
        /// <param name="sha">The SHA the lane waits for.</param>
        /// <returns>The lane.</returns>
        private int Allocate(string sha)
        {
            var color = _nextColor++;
            var free = _lanes.IndexOf(null);
            if (free >= 0)
            {
                _lanes[free] = sha;
                _colors[free] = color;
                return free;
            }

            _lanes.Add(sha);
            _colors.Add(color);
            return _lanes.Count - 1;
        }

        /// <summary>Drops free lanes from the right so the graph narrows when branches end.</summary>
        private void TrimFreeLanes()
        {
            while (_lanes.Count > 0 && _lanes[^1] is null)
            {
                _lanes.RemoveAt(_lanes.Count - 1);
                _colors.RemoveAt(_colors.Count - 1);
            }
        }
    }
}
