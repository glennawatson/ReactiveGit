// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace ReactiveGit.Gui.Core.Models.Graph;

/// <summary>
/// One line drawn in half of a commit graph row. An upper edge runs from the top of the row to its middle, and a lower
/// edge runs from the middle to the bottom.
/// </summary>
/// <param name="FromLane">The lane the line starts in.</param>
/// <param name="ToLane">The lane the line ends in.</param>
/// <param name="IsUpper"><see langword="true"/> for the upper half of the row; <see langword="false"/> for the lower half.</param>
/// <param name="ColorIndex">The colour of the line. Each branch line keeps one colour all the way down.</param>
[System.Diagnostics.DebuggerDisplay("{FromLane} -> {ToLane}")]
public readonly record struct GraphEdge(int FromLane, int ToLane, bool IsUpper, int ColorIndex);
