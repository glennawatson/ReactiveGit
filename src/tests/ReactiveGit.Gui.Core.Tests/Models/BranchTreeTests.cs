// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.ObjectModel;
using System.Diagnostics;
using ReactiveGit.Gui.Core.Models;
using ReactiveGit.Library.Core.Model;

namespace ReactiveGit.Gui.Core.Tests.Models;

/// <summary>Tests for <see cref="BranchTree"/>.</summary>
[DebuggerDisplay(nameof(BranchTreeTests))]
public class BranchTreeTests
{
    /// <summary>A branch name that is also used as a folder name.</summary>
    private const string Feature = "feature";

    /// <summary>The branch every repository has.</summary>
    private const string Main = "main";

    /// <summary>The tree under test.</summary>
    private readonly ObservableCollection<BranchNode> _roots = [];

    /// <summary>Verifies that a name with slashes becomes folders with the branch as the leaf.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Add_NameWithSlashes_CreatesFolders()
    {
        var added = BranchTree.Add(_roots, Branch("origin/feature/login"));

        await Assert.That(added).IsTrue();
        await Assert.That(_roots).Count().IsEqualTo(1);
        var origin = await Assert.That(_roots[0]).IsTypeOf<BranchFolder>();
        await Assert.That(origin!.FullName).IsEqualTo("origin");
        var feature = await Assert.That(origin.Children[0]).IsTypeOf<BranchFolder>();
        await Assert.That(feature!.FullName).IsEqualTo("origin/feature");
        var leaf = await Assert.That(feature.Children[0]).IsTypeOf<BranchLeaf>();
        await Assert.That(leaf!.Name).IsEqualTo("login");
        await Assert.That(leaf.FullName).IsEqualTo("origin/feature/login");
    }

    /// <summary>Verifies that folders are shared and each level stays sorted, ignoring case.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Add_SeveralBranches_SharesFoldersAndSorts()
    {
        foreach (var name in (string[])[Main, "feature/b", "Feature/a", "develop"])
        {
            _ = BranchTree.Add(_roots, Branch(name));
        }

        await Assert.That(Names(_roots)).IsEquivalentTo(["develop", Feature, Main], TUnit.Assertions.Enums.CollectionOrdering.Matching);
        var feature = (BranchFolder)_roots[1];
        await Assert.That(Names(feature.Children)).IsEquivalentTo(["a", "b"], TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }

    /// <summary>Verifies that a branch whose name is already a folder is refused.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Add_NameClashesWithFolder_ReturnsFalse()
    {
        _ = BranchTree.Add(_roots, Branch("feature/a"));

        var added = BranchTree.Add(_roots, Branch(Feature));

        await Assert.That(added).IsFalse();
        await Assert.That(_roots).Count().IsEqualTo(1);
    }

    /// <summary>Verifies that a branch under an existing branch name is refused.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Add_FolderClashesWithBranch_ReturnsFalse()
    {
        _ = BranchTree.Add(_roots, Branch(Feature));

        await Assert.That(BranchTree.Add(_roots, Branch("feature/a"))).IsFalse();
    }

    /// <summary>Verifies that adding the same branch twice is refused.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Add_Duplicate_ReturnsFalse()
    {
        _ = BranchTree.Add(_roots, Branch(Main));

        await Assert.That(BranchTree.Add(_roots, Branch(Main))).IsFalse();
    }

    /// <summary>Verifies that a name made only of slashes is refused.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Add_OnlySlashes_ReturnsFalse() => await Assert.That(BranchTree.Add(_roots, Branch("//"))).IsFalse();

    /// <summary>Creates a local branch that is not checked out.</summary>
    /// <param name="name">The branch name.</param>
    /// <returns>The branch.</returns>
    private static GitBranch Branch(string name) => new(name, isRemote: false, isCheckedOut: false);

    /// <summary>Lists the names on one level of the tree.</summary>
    /// <param name="level">The level.</param>
    /// <returns>The names, in order.</returns>
    private static List<string> Names(ObservableCollection<BranchNode> level)
    {
        var names = new List<string>(level.Count);
        foreach (var node in level)
        {
            names.Add(node.Name);
        }

        return names;
    }
}
