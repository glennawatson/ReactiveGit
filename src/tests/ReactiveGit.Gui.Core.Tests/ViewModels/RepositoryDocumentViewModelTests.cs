// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using ReactiveGit.Gui.Core.ViewModels;
using ReactiveGit.Library.Core.Model;
using ReactiveUI.Primitives;

namespace ReactiveGit.Gui.Core.Tests.ViewModels;

/// <summary>Tests for <see cref="RepositoryDocumentViewModel"/>.</summary>
[DebuggerDisplay(nameof(RepositoryDocumentViewModelTests))]
public class RepositoryDocumentViewModelTests
{
    /// <summary>The branch used by the status text tests.</summary>
    private static readonly GitBranch Main = new("main", isRemote: false, isCheckedOut: true);

    /// <summary>The output panel shared by the documents under test.</summary>
    private readonly OutputViewModel _output = new();

    /// <summary>The dialogs used by the documents under test.</summary>
    private readonly DialogInteractions _dialogs = new();

    /// <summary>Verifies the toolbar text for each tracking state.</summary>
    /// <param name="upstream">The upstream, or <see langword="null"/>.</param>
    /// <param name="ahead">Commits to push.</param>
    /// <param name="behind">Commits to pull.</param>
    /// <param name="expected">The expected text.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    [Arguments(null, 0, 0, "main: not published")]
    [Arguments("origin/main", 0, 0, "main: up to date with origin/main")]
    [Arguments("origin/main", 2, 1, "main: 2 to push, 1 to pull (origin/main)")]
    public async Task FormatSyncStatus_TrackingState_DescribesIt(string? upstream, int ahead, int behind, string expected)
    {
        var text = RepositoryDocumentViewModel.FormatSyncStatus(Main, new(upstream, ahead, behind));

        await Assert.That(text).IsEqualTo(expected);
    }

    /// <summary>Verifies the toolbar text when HEAD is detached.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task FormatSyncStatus_NoBranch_SaysDetached()
    {
        var text = RepositoryDocumentViewModel.FormatSyncStatus(null, null);

        await Assert.That(text).IsEqualTo("Detached HEAD");
    }

    /// <summary>Verifies that asking for a file's history from the working copy opens the inspector on that file.</summary>
    /// <param name="cancellationToken">Cancels the test.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task ShowFileHistoryCommand_FromWorkingCopy_OpensInspector(CancellationToken cancellationToken)
    {
        await using var repository = await SidePanelTestHelpers.CreateWithCommitAsync(cancellationToken);
        await File.WriteAllTextAsync(Path.Combine(repository.Path, "first.txt"), "changed", cancellationToken);
        using var document = new RepositoryDocumentViewModel(new(repository.Path, watchFiles: false), _output, _dialogs);
        await Assert.That(() => document.WorkingCopy.Unstaged.Count).WaitsFor(static count => count.IsEqualTo(1), SidePanelTestHelpers.LoadTimeout, cancellationToken: cancellationToken);

        document.WorkingCopy.SelectedUnstaged = document.WorkingCopy.Unstaged[0];
        _ = await document.WorkingCopy.ShowFileHistoryCommand.Execute().LastAsync(cancellationToken);

        // The command publishes its result to subscribers on the main thread scheduler, after Execute completes.
        await Assert.That(() => document.Inspector?.Path).WaitsFor(static path => path.IsEqualTo("first.txt"), SidePanelTestHelpers.LoadTimeout, cancellationToken: cancellationToken);
        await Assert.That(document.SelectedTab).IsEqualTo(RepositoryDocumentViewModel.InspectorTab);
        await Assert.That(() => document.Inspector!.Commits.Count).WaitsFor(static count => count.IsEqualTo(1), SidePanelTestHelpers.LoadTimeout, cancellationToken: cancellationToken);
        await Assert.That(() => document.Inspector!.BlameLines.Count).WaitsFor(static count => count.IsEqualTo(1), SidePanelTestHelpers.LoadTimeout, cancellationToken: cancellationToken);
    }

    /// <summary>Verifies that a branch with no upstream is described as not published.</summary>
    /// <param name="cancellationToken">Cancels the test.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task SyncStatus_BranchWithoutUpstream_SaysNotPublished(CancellationToken cancellationToken)
    {
        await using var repository = await SidePanelTestHelpers.CreateWithCommitAsync(cancellationToken);

        using var document = new RepositoryDocumentViewModel(new(repository.Path, watchFiles: false), _output, _dialogs);

        await Assert.That(() => document.SyncStatus).WaitsFor(static text => text.IsEqualTo("main: not published"), SidePanelTestHelpers.LoadTimeout, cancellationToken: cancellationToken);
    }
}
