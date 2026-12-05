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
    /// <summary>The status of a main branch with no upstream.</summary>
    private const string NotPublished = "main: not published";

    /// <summary>The status of a main branch that matches its upstream.</summary>
    private const string UpToDate = "main: up to date with origin/main";

    /// <summary>The status of a main branch one commit behind its upstream.</summary>
    private const string OneToPull = "main: 0 to push, 1 to pull (origin/main)";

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
    [Arguments(null, 0, 0, NotPublished)]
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

        // The inspector is set before the tab switches to it, so the tab can lag the inspector by a moment.
        await Assert.That(() => document.SelectedTab)
            .WaitsFor(static tab => tab.IsEqualTo(RepositoryDocumentViewModel.InspectorTab), SidePanelTestHelpers.LoadTimeout, cancellationToken: cancellationToken);
        await Assert.That(() => document.Inspector!.Commits.Count).WaitsFor(static count => count.IsEqualTo(1), SidePanelTestHelpers.LoadTimeout, cancellationToken: cancellationToken);
        await Assert.That(() => document.Inspector!.BlameLines.Count).WaitsFor(static count => count.IsEqualTo(1), SidePanelTestHelpers.LoadTimeout, cancellationToken: cancellationToken);
    }

    /// <summary>Verifies that closing the inspector goes back to the history.</summary>
    /// <param name="cancellationToken">Cancels the test.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task CloseInspectorCommand_InspectorOpen_ShowsHistory(CancellationToken cancellationToken)
    {
        await using var repository = await SidePanelTestHelpers.CreateWithCommitAsync(cancellationToken);
        using var document = new RepositoryDocumentViewModel(new(repository.Path, watchFiles: false), _output, _dialogs);
        await Assert.That(() => document.History.Rows.Count).WaitsFor(static count => count.IsEqualTo(1), SidePanelTestHelpers.LoadTimeout, cancellationToken: cancellationToken);
        document.History.SelectedRow = document.History.Rows[0];
        await Assert.That(() => document.History.SelectedFile).WaitsFor(static file => file.IsNotNull(), SidePanelTestHelpers.LoadTimeout, cancellationToken: cancellationToken);
        _ = await document.History.ShowFileHistoryCommand.Execute().LastAsync(cancellationToken);
        await Assert.That(() => document.Inspector).WaitsFor(static inspector => inspector.IsNotNull(), SidePanelTestHelpers.LoadTimeout, cancellationToken: cancellationToken);
        await document.RefreshAsync(cancellationToken);

        _ = await document.CloseInspectorCommand.Execute().LastAsync(cancellationToken);

        await Assert.That(document.Inspector).IsNull();
        await Assert.That(document.SelectedTab).IsEqualTo(RepositoryDocumentViewModel.HistoryTab);
    }

    /// <summary>Verifies that pushing a branch with no upstream publishes it, and that fetch and pull bring in a commit made on the remote.</summary>
    /// <param name="cancellationToken">Cancels the test.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task PushFetchPull_WithRemote_SyncsBranch(CancellationToken cancellationToken)
    {
        await using var repository = await SidePanelTestHelpers.CreateWithCommitAsync(cancellationToken);
        await using var server = await SidePanelTestHelpers.CreateRemoteAsync(repository, cancellationToken);
        using var document = new RepositoryDocumentViewModel(new(repository.Path, watchFiles: false), _output, _dialogs);
        await Assert.That(() => document.SyncStatus).WaitsFor(static text => text.IsEqualTo(NotPublished), SidePanelTestHelpers.LoadTimeout, cancellationToken: cancellationToken);

        _ = await document.PushCommand.Execute(false).LastAsync(cancellationToken);
        await Assert.That(() => document.SyncStatus).WaitsFor(static text => text.IsEqualTo(UpToDate), SidePanelTestHelpers.LoadTimeout, cancellationToken: cancellationToken);

        var remoteHead = await server.CommitFileAsync("remote.txt", "from the remote", cancellationToken);
        _ = await document.FetchCommand.Execute().LastAsync(cancellationToken);
        await Assert.That(() => document.SyncStatus).WaitsFor(static text => text.IsEqualTo(OneToPull), SidePanelTestHelpers.LoadTimeout, cancellationToken: cancellationToken);

        _ = await document.PullCommand.Execute(false).LastAsync(cancellationToken);
        await Assert.That(await repository.HeadAsync(cancellationToken)).IsEqualTo(remoteHead);
    }

    /// <summary>Verifies that pushing with no remote says so in the output.</summary>
    /// <param name="cancellationToken">Cancels the test.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task PushCommand_NoRemote_ReportsError(CancellationToken cancellationToken)
    {
        await using var repository = await SidePanelTestHelpers.CreateWithCommitAsync(cancellationToken);
        using var document = new RepositoryDocumentViewModel(new(repository.Path, watchFiles: false), _output, _dialogs);
        await Assert.That(() => document.SyncStatus).WaitsFor(static text => text.IsEqualTo(NotPublished), SidePanelTestHelpers.LoadTimeout, cancellationToken: cancellationToken);

        _ = await document.PushCommand.Execute(false).LastAsync(cancellationToken);

        await Assert.That(_output.Text).Contains("no remote");
    }

    /// <summary>Verifies that a branch with no upstream is described as not published.</summary>
    /// <param name="cancellationToken">Cancels the test.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task SyncStatus_BranchWithoutUpstream_SaysNotPublished(CancellationToken cancellationToken)
    {
        await using var repository = await SidePanelTestHelpers.CreateWithCommitAsync(cancellationToken);

        using var document = new RepositoryDocumentViewModel(new(repository.Path, watchFiles: false), _output, _dialogs);

        await Assert.That(() => document.SyncStatus).WaitsFor(static text => text.IsEqualTo(NotPublished), SidePanelTestHelpers.LoadTimeout, cancellationToken: cancellationToken);
    }
}
