// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using ReactiveGit.Gui.Core.Models;
using ReactiveGit.Gui.Core.ViewModels;
using ReactiveGit.Library.Core.Model;
using ReactiveUI.Primitives;

namespace ReactiveGit.Gui.Core.Tests.ViewModels;

/// <summary>Tests for the commit commands of <see cref="CommitHistoryViewModel"/> and the commands it shares with every history panel.</summary>
[DebuggerDisplay(nameof(CommitHistoryViewModelTests))]
public class CommitHistoryViewModelTests
{
    /// <summary>The file added by the second commit.</summary>
    private const string SecondFile = "second.txt";

    /// <summary>The message of the second commit.</summary>
    private const string SecondMessage = "second";

    /// <summary>The number of commits once the second is made.</summary>
    private const int TwoCommits = 2;

    /// <summary>The name given to new branches and tags.</summary>
    private const string NewName = "here";

    /// <summary>The git arguments that print the checked-out branch.</summary>
    private static readonly string[] ShowCurrentBranch = ["branch", "--show-current"];

    /// <summary>The output panel shared by the panels under test.</summary>
    private readonly OutputViewModel _output = new();

    /// <summary>The dialogs, answered by the tests.</summary>
    private readonly DialogInteractions _dialogs = new();

    /// <summary>Verifies that a branch made at an older commit starts there and is checked out.</summary>
    /// <param name="cancellationToken">Cancels the test.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task CreateBranchHereCommand_OlderCommit_ChecksOutBranchThere(CancellationToken cancellationToken)
    {
        await using var repository = await SidePanelTestHelpers.CreateWithCommitAsync(cancellationToken);
        var first = await repository.HeadAsync(cancellationToken);
        _ = await repository.CommitFileAsync(SecondFile, SecondMessage, cancellationToken);
        using var details = new RepositoryDetails(repository.Path, watchFiles: false);
        using var prompt = _dialogs.Prompt.RegisterHandler(static context => context.SetOutput(NewName));
        var panel = await LoadAsync(details, TwoCommits, cancellationToken);

        panel.SelectedRow = panel.Rows[1];
        _ = await panel.CreateBranchHereCommand.Execute().LastAsync(cancellationToken);

        var current = await repository.GitAsync(ShowCurrentBranch, cancellationToken);
        await Assert.That(current[0]).IsEqualTo(NewName);
        await Assert.That(await repository.HeadAsync(cancellationToken)).IsEqualTo(first);
    }

    /// <summary>Verifies that a tag made at an older commit points there.</summary>
    /// <param name="cancellationToken">Cancels the test.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task CreateTagHereCommand_OlderCommit_TagsIt(CancellationToken cancellationToken)
    {
        await using var repository = await SidePanelTestHelpers.CreateWithCommitAsync(cancellationToken);
        var first = await repository.HeadAsync(cancellationToken);
        _ = await repository.CommitFileAsync(SecondFile, SecondMessage, cancellationToken);
        using var details = new RepositoryDetails(repository.Path, watchFiles: false);
        using var prompt = _dialogs.Prompt.RegisterHandler(static context => context.SetOutput(NewName));
        var panel = await LoadAsync(details, TwoCommits, cancellationToken);

        panel.SelectedRow = panel.Rows[1];
        _ = await panel.CreateTagHereCommand.Execute().LastAsync(cancellationToken);

        var tagged = await repository.GitAsync(["rev-parse", NewName], cancellationToken);
        await Assert.That(tagged[0]).IsEqualTo(first);
    }

    /// <summary>Verifies that a confirmed hard reset moves the branch back to the selected commit.</summary>
    /// <param name="cancellationToken">Cancels the test.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task ResetCommand_HardConfirmed_MovesBranch(CancellationToken cancellationToken)
    {
        await using var repository = await SidePanelTestHelpers.CreateWithCommitAsync(cancellationToken);
        var first = await repository.HeadAsync(cancellationToken);
        _ = await repository.CommitFileAsync(SecondFile, SecondMessage, cancellationToken);
        using var details = new RepositoryDetails(repository.Path, watchFiles: false);
        using var confirm = _dialogs.Confirm.RegisterHandler(static context => context.SetOutput(true));
        var panel = await LoadAsync(details, TwoCommits, cancellationToken);

        panel.SelectedRow = panel.Rows[1];
        _ = await panel.ResetCommand.Execute(ResetMode.Hard).LastAsync(cancellationToken);

        await Assert.That(await repository.HeadAsync(cancellationToken)).IsEqualTo(first);
        await Assert.That(File.Exists(Path.Combine(repository.Path, SecondFile))).IsFalse();
    }

    /// <summary>Verifies that checking out an older commit detaches HEAD there.</summary>
    /// <param name="cancellationToken">Cancels the test.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task CheckoutCommand_OlderCommit_DetachesHead(CancellationToken cancellationToken)
    {
        await using var repository = await SidePanelTestHelpers.CreateWithCommitAsync(cancellationToken);
        var first = await repository.HeadAsync(cancellationToken);
        _ = await repository.CommitFileAsync(SecondFile, SecondMessage, cancellationToken);
        using var details = new RepositoryDetails(repository.Path, watchFiles: false);
        var panel = await LoadAsync(details, TwoCommits, cancellationToken);

        panel.SelectedRow = panel.Rows[1];
        _ = await panel.CheckoutCommand.Execute(false).LastAsync(cancellationToken);

        await Assert.That(await repository.HeadAsync(cancellationToken)).IsEqualTo(first);
        await Assert.That(await repository.GitAsync(ShowCurrentBranch, cancellationToken)).IsEmpty();
    }

    /// <summary>Verifies that cherry-picking a commit from another branch applies it to the current branch.</summary>
    /// <param name="cancellationToken">Cancels the test.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task CherryPickCommand_CommitOnOtherBranch_AppliesIt(CancellationToken cancellationToken)
    {
        await using var repository = await SidePanelTestHelpers.CreateWithCommitAsync(cancellationToken);
        _ = await repository.GitAsync(["checkout", "-b", "feature"], cancellationToken);
        _ = await repository.CommitFileAsync(SecondFile, "feature work", cancellationToken);
        _ = await repository.GitAsync(["checkout", "main"], cancellationToken);
        using var details = new RepositoryDetails(repository.Path, watchFiles: false);
        var panel = await LoadAsync(details, 1, cancellationToken);

        panel.ShowAllBranches = true;
        await Assert.That(() => panel.Rows.Count).WaitsFor(static count => count.IsEqualTo(TwoCommits), SidePanelTestHelpers.LoadTimeout, cancellationToken: cancellationToken);
        panel.SelectedRow = panel.Rows[0];
        _ = await panel.CherryPickCommand.Execute().LastAsync(cancellationToken);

        await Assert.That(File.Exists(Path.Combine(repository.Path, SecondFile))).IsTrue();
        await Assert.That(await repository.GitAsync(ShowCurrentBranch, cancellationToken)).Contains("main");
    }

    /// <summary>Verifies that a confirmed revert adds a commit that undoes the selected one.</summary>
    /// <param name="cancellationToken">Cancels the test.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task RevertCommand_Confirmed_UndoesCommit(CancellationToken cancellationToken)
    {
        await using var repository = await SidePanelTestHelpers.CreateWithCommitAsync(cancellationToken);
        _ = await repository.CommitFileAsync(SecondFile, SecondMessage, cancellationToken);
        using var details = new RepositoryDetails(repository.Path, watchFiles: false);
        using var confirm = _dialogs.Confirm.RegisterHandler(static context => context.SetOutput(true));
        var panel = await LoadAsync(details, TwoCommits, cancellationToken);

        panel.SelectedRow = panel.Rows[0];
        _ = await panel.RevertCommand.Execute().LastAsync(cancellationToken);

        await Assert.That(File.Exists(Path.Combine(repository.Path, SecondFile))).IsFalse();
        var subject = await repository.GitAsync(["log", "-1", "--format=%s"], cancellationToken);
        await Assert.That(subject[0]).StartsWith("Revert");
    }

    /// <summary>Verifies that selecting a commit shows its message, files and the first file's diff.</summary>
    /// <param name="cancellationToken">Cancels the test.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task SelectedRow_Commit_ShowsDetails(CancellationToken cancellationToken)
    {
        await using var repository = await SidePanelTestHelpers.CreateWithCommitAsync(cancellationToken);
        using var details = new RepositoryDetails(repository.Path, watchFiles: false);
        var panel = await LoadAsync(details, 1, cancellationToken);

        panel.SelectedRow = panel.Rows[0];

        await Assert.That(() => panel.ChangedFiles.Count).WaitsFor(static count => count.IsEqualTo(1), SidePanelTestHelpers.LoadTimeout, cancellationToken: cancellationToken);
        await Assert.That(() => panel.SelectedDiff.Lines.Count).WaitsFor(static count => count.IsGreaterThan(0), SidePanelTestHelpers.LoadTimeout, cancellationToken: cancellationToken);
        await Assert.That(panel.SelectedMessage).Contains("first");
        var path = await panel.ShowFileHistoryCommand.Execute().LastAsync(cancellationToken);
        await Assert.That(path).IsEqualTo("first.txt");
    }

    /// <summary>Creates a history panel and waits for its rows.</summary>
    /// <param name="details">The repository.</param>
    /// <param name="rows">The number of rows to wait for.</param>
    /// <param name="cancellationToken">Cancels the wait.</param>
    /// <returns>The loaded panel.</returns>
    private async Task<CommitHistoryViewModel> LoadAsync(RepositoryDetails details, int rows, CancellationToken cancellationToken)
    {
        var panel = new CommitHistoryViewModel(_output, _dialogs) { Repository = details };
        await Assert.That(() => panel.Rows.Count).WaitsFor(count => count.IsEqualTo(rows), SidePanelTestHelpers.LoadTimeout, cancellationToken: cancellationToken);
        return panel;
    }
}
