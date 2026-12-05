// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using ReactiveGit.Library.Core.Model;

namespace ReactiveGit.Gui.Core.Models;

/// <summary>A branch in the branch tree.</summary>
/// <param name="name">The last part of the branch name.</param>
/// <param name="branch">The branch.</param>
[DebuggerDisplay("{FullName,nq}")]
public sealed class BranchLeaf(string name, GitBranch branch) : BranchNode(name, branch?.FriendlyName ?? throw new ArgumentNullException(nameof(branch)))
{
    /// <summary>Gets the branch.</summary>
    public GitBranch Branch { get; } = branch;
}
