// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using ReactiveGit.Gui.Core.Models;
using ReactiveGit.Gui.Core.ViewModels;
using ReactiveGit.Library.Core.Model;
using ReactiveUI.Primitives;

namespace ReactiveGit.Gui.Core.Tests.ViewModels;

/// <summary>Tests for the side panels and the commit history, run against a real repository.</summary>
[DebuggerDisplay(nameof(PanelViewModelTests))]
public class PanelViewModelTests
{
    /// <summary>The file and message of the first commit.</summary>
    private const string First = "first";

    /// <summary>The file and message of the second commit.</summary>
    private const string Second = "second";

    /// <summary>The number of commits in a two-commit repository.</summary>
    private const int TwoCommits = 2;

    /// <summary>The position of the reset menu in the action menu.</summary>
    private const int ResetMenuIndex = 4;

    /// <summary>The git command that manages branches.</summary>
    private const string BranchCommand = "branch";

    /// <summary>How long to wait for a panel to load.</summary>
    private static readonly TimeSpan LoadTimeout = TimeSpan.FromSeconds(30);

    /// <summary>The titles of the top-level actions, in menu order.</summary>
    private static readonly string[] ActionTitles = ["Check out", "Check out, discarding changes", "New branch here...", "New tag here...", "Reset current branch here", "Push tag", "Delete tag"];

    /// <summary>The reset modes, in menu order.</summary>
    private static readonly object?[] ResetModes = [ResetMode.Hard, ResetMode.Mixed, ResetMode.Soft];

    /// <summary>The output panel shared by the panels under test.</summary>
    private readonly OutputViewModel _output = new();

    /// <summary>The dialogs shared by the panels under test.</summary>
    private readonly DialogInteractions _dialogs = new();

    /// <summary>Verifies that pointing the tags panel at a repository loads its tags.</summary>
    /// <param name="cancellationToken">Cancels the test.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Tags_RepositorySet_LoadsTags(CancellationToken cancellationToken)
    {
        await using var repository = await CreateRepositoryAsync(commits: 1, cancellationToken);
        _ = await repository.GitAsync(["tag", "v1"], cancellationToken);
        using var details = new RepositoryDetails(repository.Path);
        var panel = new TagsViewModel(_output, _dialogs) { Repository = details };

        await Assert.That(() => panel.Tags.Count).WaitsFor(static count => count.IsEqualTo(1), LoadTimeout, cancellationToken: cancellationToken);
        await Assert.That(panel.Tags[0].Name).IsEqualTo("v1");
    }

    /// <summary>Verifies that clearing the repository empties the panel.</summary>
    /// <param name="cancellationToken">Cancels the test.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Tags_RepositoryCleared_EmptiesPanel(CancellationToken cancellationToken)
    {
        await using var repository = await CreateRepositoryAsync(commits: 1, cancellationToken);
        _ = await repository.GitAsync(["tag", "v1"], cancellationToken);
        using var details = new RepositoryDetails(repository.Path);
        var panel = new TagsViewModel(_output, _dialogs) { Repository = details };
        await Assert.That(() => panel.Tags.Count).WaitsFor(static count => count.IsEqualTo(1), LoadTimeout, cancellationToken: cancellationToken);

        panel.Repository = null;

        await Assert.That(() => panel.Tags.Count).WaitsFor(static count => count.IsEqualTo(0), LoadTimeout, cancellationToken: cancellationToken);
    }

    /// <summary>Verifies that the branch tree shows local branches in folders, marking the checked-out one.</summary>
    /// <param name="cancellationToken">Cancels the test.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Branches_RepositorySet_BuildsTree(CancellationToken cancellationToken)
    {
        await using var repository = await CreateRepositoryAsync(commits: 1, cancellationToken);
        _ = await repository.GitAsync([BranchCommand, "feature/login"], cancellationToken);
        using var details = new RepositoryDetails(repository.Path);
        var panel = new BranchesViewModel(_output, _dialogs) { Repository = details };

        await Assert.That(() => panel.Roots.Count).WaitsFor(static count => count.IsEqualTo(TwoCommits), LoadTimeout, cancellationToken: cancellationToken);
        var feature = await Assert.That(panel.Roots[0]).IsTypeOf<BranchFolder>();
        await Assert.That(feature!.Children[0].FullName).IsEqualTo("feature/login");
        var main = await Assert.That(panel.Roots[1]).IsTypeOf<BranchLeaf>();
        await Assert.That(main!.Branch.IsCheckedOut).IsTrue();
    }

    /// <summary>Verifies that the checkout command switches to the selected branch.</summary>
    /// <param name="cancellationToken">Cancels the test.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Branches_CheckoutSelected_SwitchesBranch(CancellationToken cancellationToken)
    {
        await using var repository = await CreateRepositoryAsync(commits: 1, cancellationToken);
        _ = await repository.GitAsync([BranchCommand, "develop"], cancellationToken);
        using var details = new RepositoryDetails(repository.Path);
        var panel = new BranchesViewModel(_output, _dialogs) { Repository = details };
        await Assert.That(() => panel.Roots.Count).WaitsFor(static count => count.IsEqualTo(TwoCommits), LoadTimeout, cancellationToken: cancellationToken);
        panel.SelectedNode = panel.Roots[0];

        _ = await panel.CheckoutCommand.Execute().LastAsync(cancellationToken);

        var current = await repository.GitAsync([BranchCommand, "--show-current"], cancellationToken);
        await Assert.That(current[0]).IsEqualTo("develop");
    }

    /// <summary>Verifies that the history lists commits newest first and shows the selected commit's message.</summary>
    /// <param name="cancellationToken">Cancels the test.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task History_RepositorySet_LoadsCommitsAndMessage(CancellationToken cancellationToken)
    {
        await using var repository = await CreateRepositoryAsync(TwoCommits, cancellationToken);
        using var details = new RepositoryDetails(repository.Path);
        var history = new CommitHistoryViewModel(_output, _dialogs) { Repository = details };

        await Assert.That(() => history.Rows.Count).WaitsFor(static count => count.IsEqualTo(TwoCommits), LoadTimeout, cancellationToken: cancellationToken);
        await Assert.That(history.Rows[0].Commit.MessageShort).IsEqualTo(Second);
        await Assert.That(history.Branch?.FriendlyName).IsEqualTo("main");

        history.SelectedRow = history.Rows[1];

        await Assert.That(() => history.SelectedMessage.Contains(First, StringComparison.Ordinal)).WaitsFor(static shown => shown.IsTrue(), LoadTimeout, cancellationToken: cancellationToken);
    }

    /// <summary>Verifies that the reflog lists the commits made on the current branch, newest first.</summary>
    /// <param name="cancellationToken">Cancels the test.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task RefLog_RepositorySet_LoadsEntries(CancellationToken cancellationToken)
    {
        await using var repository = await CreateRepositoryAsync(TwoCommits, cancellationToken);
        var head = await repository.HeadAsync(cancellationToken);
        using var details = new RepositoryDetails(repository.Path);
        var panel = new RefLogViewModel(_output, _dialogs) { Repository = details };

        await Assert.That(() => panel.Entries.Count).WaitsFor(static count => count.IsEqualTo(TwoCommits), LoadTimeout, cancellationToken: cancellationToken);
        await Assert.That(panel.Entries[0].Sha).IsEqualTo(head);
    }

    /// <summary>Verifies that a reset the user declines leaves the branch alone.</summary>
    /// <param name="cancellationToken">Cancels the test.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Reset_Declined_LeavesBranch(CancellationToken cancellationToken)
    {
        await using var repository = await CreateRepositoryAsync(commits: 1, cancellationToken);
        var first = await repository.HeadAsync(cancellationToken);
        var second = await repository.CommitFileAsync(Second, Second, cancellationToken);
        _ = _dialogs.Confirm.RegisterHandler(static context => context.SetOutput(false));
        using var details = new RepositoryDetails(repository.Path);
        var panel = new TagsViewModel(_output, _dialogs) { Repository = details, SelectedObject = Target(first) };

        _ = await panel.ResetCommand.Execute(ResetMode.Hard).LastAsync(cancellationToken);

        await Assert.That(await repository.HeadAsync(cancellationToken)).IsEqualTo(second);
    }

    /// <summary>Verifies that a confirmed hard reset moves the branch to the selected commit.</summary>
    /// <param name="cancellationToken">Cancels the test.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Reset_Confirmed_MovesBranch(CancellationToken cancellationToken)
    {
        await using var repository = await CreateRepositoryAsync(commits: 1, cancellationToken);
        var first = await repository.HeadAsync(cancellationToken);
        _ = await repository.CommitFileAsync(Second, Second, cancellationToken);
        string? question = null;
        _ = _dialogs.Confirm.RegisterHandler(context =>
        {
            question = context.Input;
            context.SetOutput(true);
        });
        using var details = new RepositoryDetails(repository.Path);
        var panel = new TagsViewModel(_output, _dialogs) { Repository = details, SelectedObject = Target(first) };

        _ = await panel.ResetCommand.Execute(ResetMode.Hard).LastAsync(cancellationToken);

        await Assert.That(await repository.HeadAsync(cancellationToken)).IsEqualTo(first);
        await Assert.That(question).Contains("hard reset");
    }

    /// <summary>Verifies that the tag action menu holds the checkouts, the create commands, the three resets and the tag commands.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Actions_TagsPanel_ListsEveryActionInOrder()
    {
        var panel = new TagsViewModel(_output, _dialogs);
        var titles = new List<string>();
        foreach (var action in panel.Actions)
        {
            titles.Add(action.Title);
        }

        var modes = new List<object?>();
        foreach (var action in panel.Actions[ResetMenuIndex].Children)
        {
            modes.Add(action.Parameter);
        }

        await Assert.That(titles).IsEquivalentTo(ActionTitles, TUnit.Assertions.Enums.CollectionOrdering.Matching);
        await Assert.That(modes).IsEquivalentTo(ResetModes, TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }

    /// <summary>Creates a repository with one or two commits.</summary>
    /// <param name="commits">The number of commits, one or two.</param>
    /// <param name="cancellationToken">Cancels the setup.</param>
    /// <returns>The repository.</returns>
    private static async Task<TemporaryGitRepository> CreateRepositoryAsync(int commits, CancellationToken cancellationToken)
    {
        var repository = await TemporaryGitRepository.CreateAsync(cancellationToken);
        _ = await repository.CommitFileAsync(First, First, cancellationToken);
        if (commits == TwoCommits)
        {
            _ = await repository.CommitFileAsync(Second, Second, cancellationToken);
        }

        return repository;
    }

    /// <summary>Creates a reflog entry pointing at a commit, used as the selected object.</summary>
    /// <param name="sha">The commit SHA.</param>
    /// <returns>The entry.</returns>
    private static GitRefLog Target(string sha) => new(sha, sha, "commit", "target", DateTimeOffset.UnixEpoch);
}
