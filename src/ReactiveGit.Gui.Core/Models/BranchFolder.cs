// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.ObjectModel;
using System.Diagnostics;

namespace ReactiveGit.Gui.Core.Models;

/// <summary>A folder in the branch tree, such as <c>feature</c> in <c>feature/login</c>.</summary>
/// <param name="name">The folder name.</param>
/// <param name="fullName">The full path of the folder.</param>
[DebuggerDisplay("{FullName,nq}/")]
public sealed class BranchFolder(string name, string fullName) : BranchNode(name, fullName)
{
    /// <summary>Gets the folders and branches inside this folder, sorted by name.</summary>
    public ObservableCollection<BranchNode> Children { get; } = [];
}
