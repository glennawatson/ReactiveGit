// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using ReactiveGit.Gui.Core.Models.Graph;

namespace ReactiveGit.Gui.Core.Tests.Models;

/// <summary>Tests for <see cref="RefLabel"/>.</summary>
[DebuggerDisplay(nameof(RefLabelTests))]
public class RefLabelTests
{
    /// <summary>The remotes of the repository under test.</summary>
    private static readonly string[] Remotes = ["origin"];

    /// <summary>Verifies that HEAD, local and remote branches and tags each get their own kind, with HEAD first.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Parse_MixedDecorations_ClassifiesEachLabel()
    {
        var labels = RefLabel.Parse(["HEAD -> main", "origin/main", "origin/HEAD", "tag: v1.0", "feature/main"], Remotes);

        RefLabel[] expected =
        [
            new("HEAD", RefLabelKind.Head),
            new("main", RefLabelKind.LocalBranch),
            new("origin/main", RefLabelKind.RemoteBranch),
            new("v1.0", RefLabelKind.Tag),
            new("feature/main", RefLabelKind.LocalBranch),
        ];
        await Assert.That(labels).IsEquivalentTo(expected, TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }

    /// <summary>Verifies that a detached HEAD is labelled on its own.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Parse_DetachedHead_LabelsHead()
    {
        var labels = RefLabel.Parse(["HEAD"], Remotes);

        await Assert.That(labels).IsEquivalentTo([new RefLabel("HEAD", RefLabelKind.Head)]);
    }

    /// <summary>Verifies that a commit without decorations has no labels.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Parse_NoDecorations_ReturnsEmpty()
    {
        var labels = RefLabel.Parse([], Remotes);

        await Assert.That(labels).IsEmpty();
    }
}
