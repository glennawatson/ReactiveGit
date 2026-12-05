// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace ReactiveGit.Gui.Core.Models.Diffs;

/// <summary>One line of a unified diff.</summary>
/// <param name="Kind">What the line shows.</param>
/// <param name="Text">The line as git printed it, including its <c>+</c>, <c>-</c> or space prefix.</param>
/// <param name="OldLineNumber">The line number in the old version, or <see langword="null"/> when the old version does not have the line.</param>
/// <param name="NewLineNumber">The line number in the new version, or <see langword="null"/> when the new version does not have the line.</param>
/// <param name="HunkIndex">The index of the hunk the line belongs to, or -1 for a file header line.</param>
[System.Diagnostics.DebuggerDisplay("{Kind} {Text,nq}")]
public sealed record DiffLine(DiffLineKind Kind, string Text, int? OldLineNumber, int? NewLineNumber, int HunkIndex);
