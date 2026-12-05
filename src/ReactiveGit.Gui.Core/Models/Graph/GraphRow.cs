// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace ReactiveGit.Gui.Core.Models.Graph;

/// <summary>What the commit graph draws next to one commit.</summary>
/// <param name="NodeLane">The lane of the commit's dot.</param>
/// <param name="NodeColorIndex">The colour of the commit's dot.</param>
/// <param name="LaneCount">The number of lanes the row uses, which sets how wide it is.</param>
/// <param name="IsMerge">Whether the commit has more than one parent.</param>
/// <param name="Edges">The lines to draw.</param>
[System.Diagnostics.DebuggerDisplay("Lane {NodeLane} of {LaneCount}, {Edges.Count} edges")]
public sealed record GraphRow(int NodeLane, int NodeColorIndex, int LaneCount, bool IsMerge, IReadOnlyList<GraphEdge> Edges);
