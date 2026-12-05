// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.ObjectModel;
using System.Runtime.CompilerServices;
using ReactiveGit.Library.Core.ExtensionMethods;
using ReactiveGit.Library.Core.Model;

namespace ReactiveGit.Gui.Core.Models;

/// <summary>Builds the branch tree, keeping each level sorted by name.</summary>
public static class BranchTree
{
    /// <summary>Adds a branch to the tree, creating folders for each <c>/</c> in its name.</summary>
    /// <param name="roots">The top level of the tree.</param>
    /// <param name="branch">The branch to add.</param>
    /// <returns>
    /// <see langword="true"/> when the branch was added. <see langword="false"/> when the name is empty or clashes with
    /// an existing branch or folder, which git itself does not allow.
    /// </returns>
    public static bool Add(ObservableCollection<BranchNode> roots, GitBranch branch)
    {
        ArgumentNullException.ThrowIfNull(roots);
        ArgumentNullException.ThrowIfNull(branch);

        var parts = branch.FriendlyName.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0)
        {
            return false;
        }

        var level = roots;
        for (var i = 0; i < parts.Length - 1; i++)
        {
            var index = Find(level, parts[i]);
            if (index >= 0)
            {
                if (level[index] is not BranchFolder existing)
                {
                    return false;
                }

                level = existing.Children;
                continue;
            }

            var folder = new BranchFolder(parts[i], string.Join('/', parts, 0, i + 1));
            level.Insert(~index, folder);
            level = folder.Children;
        }

        var leafIndex = Find(level, parts[^1]);
        if (leafIndex >= 0)
        {
            return false;
        }

        level.Insert(~leafIndex, new BranchLeaf(parts[^1], branch));
        return true;
    }

    /// <summary>Finds the leaf of a branch by its full name.</summary>
    /// <param name="roots">The top level of the tree.</param>
    /// <param name="friendlyName">The branch name, such as <c>feature/login</c>.</param>
    /// <returns>The leaf, or <see langword="null"/> when the tree has no such branch.</returns>
    public static BranchLeaf? FindLeaf(ObservableCollection<BranchNode> roots, string? friendlyName)
    {
        ArgumentNullException.ThrowIfNull(roots);

        var parts = friendlyName?.Split('/', StringSplitOptions.RemoveEmptyEntries) ?? [];
        var level = roots;
        for (var i = 0; i < parts.Length; i++)
        {
            var index = Find(level, parts[i]);
            if (index < 0)
            {
                return null;
            }

            switch (level[index])
            {
                case BranchLeaf leaf when i == parts.Length - 1:
                {
                    return leaf;
                }

                case BranchFolder folder:
                {
                    level = folder.Children;
                    break;
                }

                default:
                {
                    return null;
                }
            }
        }

        return null;
    }

    /// <summary>Finds a node by name in a sorted level.</summary>
    /// <param name="level">The level.</param>
    /// <param name="name">The name.</param>
    /// <returns>The index, or the complement of the insertion point when there is no such node.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static int Find(ObservableCollection<BranchNode> level, string name) =>
        level.BinarySearchIndexOfBy(static (node, key) => StringComparer.OrdinalIgnoreCase.Compare(node.Name, key), name);
}
