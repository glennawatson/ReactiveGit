// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace ReactiveGit.Gui.Core.Models.Graph;

/// <summary>What a label next to a commit points at.</summary>
public enum RefLabelKind
{
    /// <summary>HEAD, the checked-out commit.</summary>
    Head = 0,

    /// <summary>A local branch.</summary>
    LocalBranch = 1,

    /// <summary>A branch on a remote, such as <c>origin/main</c>.</summary>
    RemoteBranch = 2,

    /// <summary>A tag.</summary>
    Tag = 3,
}
