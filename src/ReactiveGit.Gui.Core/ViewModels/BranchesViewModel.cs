// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.ObjectModel;
using System.Diagnostics;
using ReactiveGit.Gui.Core.Models;
using ReactiveGit.Library.Core.Model;
using ReactiveUI;
using ReactiveUI.Binding;
using ReactiveUI.Primitives;
using ReactiveUI.SourceGenerators;

namespace ReactiveGit.Gui.Core.ViewModels;

/// <summary>The branches panel. Shows local and remote branches as a tree, with commands for the selected branch.</summary>
[DebuggerDisplay("Branches: {Roots.Count}")]
public sealed partial class BranchesViewModel : RepositoryPanelViewModel
{
    /// <summary>The dialogs used to confirm actions and ask for names.</summary>
    private readonly DialogInteractions _dialogs;

    /// <summary>Initializes a new instance of the <see cref="BranchesViewModel"/> class.</summary>
    /// <param name="output">The output panel that receives errors.</param>
    /// <param name="dialogs">The dialogs used to confirm actions and ask for names.</param>
    public BranchesViewModel(OutputViewModel output, DialogInteractions dialogs)
        : base(output)
    {
        ArgumentNullException.ThrowIfNull(dialogs);

        _dialogs = dialogs;
        var selectedBranch = this.WhenAnyValue(static x => x.SelectedNode, static x => x.Repository, static (node, repository) => repository is null ? null : (node as BranchLeaf)?.Branch);
        var canUseOtherLocalBranch = selectedBranch.Map(static branch => branch is { IsCheckedOut: false, IsRemote: false });
        var canUseOtherBranch = selectedBranch.Map(static branch => branch is { IsCheckedOut: false });

        CheckoutCommand = ReactiveCommand.CreateFromTask(CheckoutSelectedAsync, canUseOtherBranch);
        CreateBranchCommand = ReactiveCommand.CreateFromTask(CreateBranchAsync, this.WhenAnyValue(static x => x.Repository, static (RepositoryDetails? repository) => repository is not null));
        RenameBranchCommand = ReactiveCommand.CreateFromTask(RenameSelectedAsync, selectedBranch.Map(static branch => branch is { IsRemote: false }));
        DeleteBranchCommand = ReactiveCommand.CreateFromTask(DeleteSelectedAsync, canUseOtherLocalBranch);
        MergeBranchCommand = ReactiveCommand.CreateFromTask(MergeSelectedAsync, canUseOtherBranch);
        PushBranchCommand = ReactiveCommand.CreateFromTask(PushSelectedAsync, selectedBranch.Map(static branch => branch is { IsRemote: false }));
        Watch(CheckoutCommand, CreateBranchCommand, RenameBranchCommand, DeleteBranchCommand, MergeBranchCommand, PushBranchCommand);
    }

    /// <inheritdoc/>
    public override string Title => "Branches";

    /// <summary>Gets the top level of the branch tree.</summary>
    public ObservableCollection<BranchNode> Roots { get; } = [];

    /// <summary>Gets or sets the selected folder or branch.</summary>
    [Reactive]
    public partial BranchNode? SelectedNode { get; set; }

    /// <summary>Gets the command that checks out the selected branch. A remote branch gets a local tracking branch.</summary>
    public ReactiveCommand<RxVoid, RxVoid> CheckoutCommand { get; }

    /// <summary>Gets the command that asks for a name and creates a branch from HEAD.</summary>
    public ReactiveCommand<RxVoid, RxVoid> CreateBranchCommand { get; }

    /// <summary>Gets the command that asks for a new name for the selected local branch.</summary>
    public ReactiveCommand<RxVoid, RxVoid> RenameBranchCommand { get; }

    /// <summary>Gets the command that deletes the selected local branch.</summary>
    public ReactiveCommand<RxVoid, RxVoid> DeleteBranchCommand { get; }

    /// <summary>Gets the command that merges the selected branch into the current branch.</summary>
    public ReactiveCommand<RxVoid, RxVoid> MergeBranchCommand { get; }

    /// <summary>Gets the command that pushes the selected local branch to the first remote, setting it as the upstream.</summary>
    public ReactiveCommand<RxVoid, RxVoid> PushBranchCommand { get; }

    /// <summary>Gets the selected branch. Only called by commands that can run when a branch is selected.</summary>
    private GitBranch SelectedBranch => ((BranchLeaf)SelectedNode!).Branch;

    /// <inheritdoc/>
    protected override async Task<Action> LoadAsync(RepositoryDetails repository, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(repository);

        var branches = await repository.Branches.GetLocalAndRemoteBranches().CollectList().LastAsync(cancellationToken).ConfigureAwait(true);
        return () =>
        {
            var selected = (SelectedNode as BranchLeaf)?.Branch.FriendlyName;
            Clear();
            foreach (var branch in branches)
            {
                _ = BranchTree.Add(Roots, branch);
            }

            // Keep the same branch selected across reloads, so a rename or checkout leaves the user where they were.
            SelectedNode = BranchTree.FindLeaf(Roots, selected);
        };
    }

    /// <inheritdoc/>
    protected override void Clear()
    {
        SelectedNode = null;
        Roots.Clear();
    }

    /// <summary>Checks out the selected branch.</summary>
    /// <param name="cancellationToken">Stops the checkout.</param>
    /// <returns>A task that completes when the checkout is done.</returns>
    private async Task CheckoutSelectedAsync(CancellationToken cancellationToken) =>
        _ = await Repository!.Branches.CheckoutBranch(SelectedBranch, force: false).LastAsync(cancellationToken).ConfigureAwait(true);

    /// <summary>Asks for a name, then creates and checks out a branch from HEAD.</summary>
    /// <param name="cancellationToken">Stops the command.</param>
    /// <returns>A task that completes when the branch exists or the user cancelled.</returns>
    private async Task CreateBranchAsync(CancellationToken cancellationToken)
    {
        var repository = Repository!;
        if (await _dialogs.AskTextAsync("New branch", "Name of the new branch, starting from HEAD", string.Empty).ConfigureAwait(true) is { } name)
        {
            _ = await repository.Branches.CreateBranch(name, startPoint: null, checkout: true).LastAsync(cancellationToken).ConfigureAwait(true);
        }
    }

    /// <summary>Asks for a new name for the selected branch, then renames it.</summary>
    /// <param name="cancellationToken">Stops the command.</param>
    /// <returns>A task that completes when the branch is renamed or the user cancelled.</returns>
    private async Task RenameSelectedAsync(CancellationToken cancellationToken)
    {
        var (repository, branch) = (Repository!, SelectedBranch);
        if (await _dialogs.AskTextAsync("Rename branch", $"New name for {branch.FriendlyName}", branch.FriendlyName).ConfigureAwait(true) is { } name
            && !string.Equals(name, branch.FriendlyName, StringComparison.Ordinal))
        {
            _ = await repository.Branches.RenameBranch(branch, name).LastAsync(cancellationToken).ConfigureAwait(true);
        }
    }

    /// <summary>Asks the user to confirm, then deletes the selected branch. Git refuses when the branch is not merged.</summary>
    /// <param name="cancellationToken">Stops the command.</param>
    /// <returns>A task that completes when the branch is deleted or the user declined.</returns>
    private async Task DeleteSelectedAsync(CancellationToken cancellationToken)
    {
        var (repository, branch) = (Repository!, SelectedBranch);
        if (await _dialogs.ConfirmAsync($"Delete the branch {branch.FriendlyName}?").ConfigureAwait(true))
        {
            _ = await repository.Branches.DeleteBranch(branch, force: false).LastAsync(cancellationToken).ConfigureAwait(true);
        }
    }

    /// <summary>Asks the user to confirm, then merges the selected branch into the current branch.</summary>
    /// <param name="cancellationToken">Stops the command.</param>
    /// <returns>A task that completes when git has finished or the user declined.</returns>
    private async Task MergeSelectedAsync(CancellationToken cancellationToken)
    {
        var (repository, branch) = (Repository!, SelectedBranch);
        if (await _dialogs.ConfirmAsync($"Merge {branch.FriendlyName} into the current branch?").ConfigureAwait(true))
        {
            _ = await repository.Merges.Merge(branch, noFastForward: false).LastAsync(cancellationToken).ConfigureAwait(true);
        }
    }

    /// <summary>Pushes the selected branch to the first remote and sets it as the branch's upstream.</summary>
    /// <param name="cancellationToken">Stops the command.</param>
    /// <returns>A task that completes when the push is done.</returns>
    private async Task PushSelectedAsync(CancellationToken cancellationToken)
    {
        var (repository, branch) = (Repository!, SelectedBranch);
        var remote = await repository.Remotes.GetRemotes().FirstOrDefaultAsync(cancellationToken).ConfigureAwait(true);
        if (remote is null)
        {
            Output.Append("error: the repository has no remote to push to.");
            return;
        }

        _ = await repository.Remotes.Push(branch, remote.Name, setUpstream: true, forceWithLease: false).LastAsync(cancellationToken).ConfigureAwait(true);
    }
}
