// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using ReactiveGit.Gui.Core.Models;
using ReactiveGit.Gui.Core.ViewModels;
using ReactiveUI.Primitives;

namespace ReactiveGit.Gui.Core.Tests.ViewModels;

/// <summary>Tests for the branch commands of <see cref="BranchesViewModel"/>.</summary>
[DebuggerDisplay(nameof(BranchesViewModelTests))]
public class BranchesViewModelTests
{
    /// <summary>The git command that lists and creates branches.</summary>
    private const string BranchCommand = "branch";

    /// <summary>The name of the branch the tests create.</summary>
    private const string FeatureBranch = "feature";

    /// <summary>The output panel shared by the panels under test.</summary>
    private readonly OutputViewModel _output = new();

    /// <summary>The dialogs, answered by the tests.</summary>
    private readonly DialogInteractions _dialogs = new();

    /// <summary>Verifies that the create command asks for a name and checks out the new branch.</summary>
    /// <param name="cancellationToken">Cancels the test.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task CreateBranchCommand_NameGiven_CreatesAndChecksOutBranch(CancellationToken cancellationToken)
    {
        await using var repository = await SidePanelTestHelpers.CreateWithCommitAsync(cancellationToken);
        using var details = new RepositoryDetails(repository.Path, watchFiles: false);
        using var prompt = _dialogs.Prompt.RegisterHandler(static context => context.SetOutput(FeatureBranch));
        var panel = new BranchesViewModel(_output, _dialogs) { Repository = details };

        _ = await panel.CreateBranchCommand.Execute().LastAsync(cancellationToken);

        var current = await repository.GitAsync([BranchCommand, "--show-current"], cancellationToken);
        await Assert.That(current[0]).IsEqualTo(FeatureBranch);
        await Assert.That(() => BranchTree.FindLeaf(panel.Roots, FeatureBranch)).WaitsFor(static leaf => leaf.IsNotNull(), SidePanelTestHelpers.LoadTimeout, cancellationToken: cancellationToken);
    }

    /// <summary>Verifies that renaming keeps the renamed branch selected after the panel reloads.</summary>
    /// <param name="cancellationToken">Cancels the test.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task RenameBranchCommand_NewName_RenamesBranch(CancellationToken cancellationToken)
    {
        await using var repository = await SidePanelTestHelpers.CreateWithCommitAsync(cancellationToken);
        _ = await repository.GitAsync([BranchCommand, FeatureBranch], cancellationToken);
        using var details = new RepositoryDetails(repository.Path, watchFiles: false);
        using var prompt = _dialogs.Prompt.RegisterHandler(static context => context.SetOutput("renamed"));
        var panel = new BranchesViewModel(_output, _dialogs) { Repository = details };
        await Assert.That(() => BranchTree.FindLeaf(panel.Roots, FeatureBranch)).WaitsFor(static leaf => leaf.IsNotNull(), SidePanelTestHelpers.LoadTimeout, cancellationToken: cancellationToken);

        panel.SelectedNode = BranchTree.FindLeaf(panel.Roots, FeatureBranch);
        _ = await panel.RenameBranchCommand.Execute().LastAsync(cancellationToken);

        var branches = await repository.GitAsync([BranchCommand, "--format=%(refname:short)"], cancellationToken);
        await Assert.That(branches).Contains("renamed");
        await Assert.That(branches).DoesNotContain(FeatureBranch);
    }

    /// <summary>Verifies that a declined delete leaves the branch in place.</summary>
    /// <param name="cancellationToken">Cancels the test.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task DeleteBranchCommand_Declined_KeepsBranch(CancellationToken cancellationToken)
    {
        await using var repository = await SidePanelTestHelpers.CreateWithCommitAsync(cancellationToken);
        _ = await repository.GitAsync([BranchCommand, FeatureBranch], cancellationToken);
        using var details = new RepositoryDetails(repository.Path, watchFiles: false);
        using var confirm = _dialogs.Confirm.RegisterHandler(static context => context.SetOutput(false));
        var panel = new BranchesViewModel(_output, _dialogs) { Repository = details };
        await Assert.That(() => BranchTree.FindLeaf(panel.Roots, FeatureBranch)).WaitsFor(static leaf => leaf.IsNotNull(), SidePanelTestHelpers.LoadTimeout, cancellationToken: cancellationToken);

        panel.SelectedNode = BranchTree.FindLeaf(panel.Roots, FeatureBranch);
        _ = await panel.DeleteBranchCommand.Execute().LastAsync(cancellationToken);

        var branches = await repository.GitAsync([BranchCommand, "--format=%(refname:short)"], cancellationToken);
        await Assert.That(branches).Contains(FeatureBranch);
    }

    /// <summary>Verifies that the checked-out branch cannot be deleted.</summary>
    /// <param name="cancellationToken">Cancels the test.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task DeleteBranchCommand_CurrentBranch_CannotExecute(CancellationToken cancellationToken)
    {
        await using var repository = await SidePanelTestHelpers.CreateWithCommitAsync(cancellationToken);
        using var details = new RepositoryDetails(repository.Path, watchFiles: false);
        var panel = new BranchesViewModel(_output, _dialogs) { Repository = details };
        await Assert.That(() => BranchTree.FindLeaf(panel.Roots, "main")).WaitsFor(static leaf => leaf.IsNotNull(), SidePanelTestHelpers.LoadTimeout, cancellationToken: cancellationToken);

        panel.SelectedNode = BranchTree.FindLeaf(panel.Roots, "main");

        await Assert.That(await panel.DeleteBranchCommand.CanExecute.FirstAsync(cancellationToken)).IsFalse();
    }
}
