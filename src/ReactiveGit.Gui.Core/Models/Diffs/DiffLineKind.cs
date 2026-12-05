// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace ReactiveGit.Gui.Core.Models.Diffs;

/// <summary>What one line of a unified diff shows.</summary>
public enum DiffLineKind
{
    /// <summary>A file header line, such as <c>diff --git</c>, <c>---</c> or <c>+++</c>.</summary>
    FileHeader = 0,

    /// <summary>A hunk header, which starts with <c>@@</c>.</summary>
    HunkHeader = 1,

    /// <summary>A line that is the same in both versions.</summary>
    Context = 2,

    /// <summary>A line that only the new version has.</summary>
    Added = 3,

    /// <summary>A line that only the old version has.</summary>
    Removed = 4,

    /// <summary>A note such as <c>\ No newline at end of file</c>.</summary>
    Note = 5,
}
