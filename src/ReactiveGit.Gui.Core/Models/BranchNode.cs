// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;

namespace ReactiveGit.Gui.Core.Models;

/// <summary>A node in the branch tree. Branch names are split on <c>/</c> into folders and leaves.</summary>
/// <param name="name">The last part of the name, shown in the tree.</param>
/// <param name="fullName">The full name up to and including this node.</param>
[DebuggerDisplay("{FullName,nq}")]
public class BranchNode(string name, string fullName)
{
    /// <summary>Gets the last part of the name, shown in the tree.</summary>
    public string Name { get; } = name;

    /// <summary>Gets the full name up to and including this node.</summary>
    public string FullName { get; } = fullName;

    /// <inheritdoc/>
    public override string ToString() => FullName;
}
