// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using ReactiveGit.Gui.Core.Models.Diffs;

namespace ReactiveGit.Gui.Core.Tests.Models;

/// <summary>Tests for <see cref="UnifiedDiff"/>.</summary>
[DebuggerDisplay(nameof(UnifiedDiffTests))]
public class UnifiedDiffTests
{
    /// <summary>The number of hunks in <see cref="TwoHunks"/>.</summary>
    private const int HunkCount = 2;

    /// <summary>The line number of <c>three</c> on both sides.</summary>
    private const int LineThree = 3;

    /// <summary>The new line number of the added line in the second hunk, and the old line number of the line after it.</summary>
    private const int LineEleven = 11;

    /// <summary>A diff of one file with two hunks.</summary>
    private static readonly string[] TwoHunks =
    [
        "diff --git a/file.txt b/file.txt",
        "index 1111111..2222222 100644",
        "--- a/file.txt",
        "+++ b/file.txt",
        "@@ -1,3 +1,3 @@",
        " one",
        "-two",
        "+TWO",
        " three",
        "@@ -10,2 +10,3 @@ heading",
        " ten",
        "+ten and a half",
        " eleven",
        "\\ No newline at end of file",
    ];

    /// <summary>Verifies that each line gets its kind and hunk.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Parse_TwoHunks_ClassifiesEveryLine()
    {
        var diff = UnifiedDiff.Parse(TwoHunks);

        await Assert.That(diff.HunkCount).IsEqualTo(HunkCount);
        await Assert.That(diff.Lines[0].Kind).IsEqualTo(DiffLineKind.FileHeader);
        await Assert.That(diff.Lines[0].HunkIndex).IsEqualTo(-1);
        await Assert.That(diff.Lines[4].Kind).IsEqualTo(DiffLineKind.HunkHeader);
        await Assert.That(diff.Lines[6].Kind).IsEqualTo(DiffLineKind.Removed);
        await Assert.That(diff.Lines[7].Kind).IsEqualTo(DiffLineKind.Added);
        await Assert.That(diff.Lines[9].HunkIndex).IsEqualTo(1);
        await Assert.That(diff.Lines[^1].Kind).IsEqualTo(DiffLineKind.Note);
    }

    /// <summary>Verifies that line numbers follow the hunk headers on both sides.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Parse_TwoHunks_NumbersOldAndNewLines()
    {
        var diff = UnifiedDiff.Parse(TwoHunks);

        // " three" is the third line on both sides.
        await Assert.That(diff.Lines[8].OldLineNumber).IsEqualTo(LineThree);
        await Assert.That(diff.Lines[8].NewLineNumber).IsEqualTo(LineThree);

        // "+ten and a half" only exists in the new file, as line 11.
        await Assert.That(diff.Lines[11].OldLineNumber).IsNull();
        await Assert.That(diff.Lines[11].NewLineNumber).IsEqualTo(LineEleven);
        await Assert.That(diff.Lines[12].OldLineNumber).IsEqualTo(LineEleven);
    }

    /// <summary>Verifies that a hunk patch keeps the file header and only that hunk.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task BuildHunkPatch_SecondHunk_HoldsHeaderAndHunk()
    {
        var patch = UnifiedDiff.Parse(TwoHunks).BuildHunkPatch(1);

        await Assert.That(patch).StartsWith("diff --git a/file.txt b/file.txt\n");
        await Assert.That(patch).Contains("+++ b/file.txt\n@@ -10,2 +10,3 @@ heading\n");
        await Assert.That(patch).DoesNotContain("+TWO");
        await Assert.That(patch).EndsWith("\\ No newline at end of file\n");
    }

    /// <summary>Verifies that asking for a hunk that does not exist fails.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task BuildHunkPatch_MissingHunk_Throws()
    {
        var diff = UnifiedDiff.Parse(TwoHunks);

        await Assert.That(() => diff.BuildHunkPatch(HunkCount)).Throws<ArgumentOutOfRangeException>();
    }

    /// <summary>Verifies that an empty diff has no lines and no hunks.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Parse_NoLines_IsEmpty()
    {
        var diff = UnifiedDiff.Parse([]);

        await Assert.That(diff.Lines).IsEmpty();
        await Assert.That(diff.HunkCount).IsEqualTo(0);
        await Assert.That(diff.Text).IsEmpty();
    }
}
