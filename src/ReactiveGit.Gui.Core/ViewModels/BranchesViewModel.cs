// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using ReactiveGit.Gui.Core.Models;
using ReactiveUI;
using ReactiveUI.Binding;
using ReactiveUI.Primitives;
using ReactiveUI.SourceGenerators;

namespace ReactiveGit.Gui.Core.ViewModels;

/// <summary>The branches panel. Shows local and remote branches as a tree and checks out the selected one.</summary>
[DebuggerDisplay("Branches: {Roots.Count}")]
public sealed partial class BranchesViewModel : RepositoryPanelViewModel
{
    /// <summary>Initializes a new instance of the <see cref="BranchesViewModel"/> class.</summary>
    /// <param name="output">The output panel that receives errors.</param>
    public BranchesViewModel(OutputViewModel output)
        : base(output)
    {
        var canCheckout = this.WhenAnyValue(static x => x.SelectedNode, static x => x.Repository, static (node, repository) => node is BranchLeaf && repository is not null);
        CheckoutCommand = ReactiveCommand.CreateFromTask(CheckoutSelectedAsync, canCheckout);
        output.Watch(CheckoutCommand.ThrownExceptions);
    }

    /// <inheritdoc/>
    public override string Title => "Branches";

    /// <summary>Gets the top level of the branch tree.</summary>
    public ObservableCollection<BranchNode> Roots { get; } = [];

    /// <summary>Gets or sets the selected folder or branch.</summary>
    [Reactive]
    public partial BranchNode? SelectedNode { get; set; }

    /// <summary>Gets the command that checks out the selected branch.</summary>
    public ReactiveCommand<RxVoid, RxVoid> CheckoutCommand { get; }

    /// <inheritdoc/>
    protected override async Task<Action> LoadAsync(RepositoryDetails repository, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(repository);
        var branches = await ObservableTasks.ToListAsync(repository.Branches.GetLocalAndRemoteBranches(), cancellationToken).ConfigureAwait(true);
        return () =>
        {
            Clear();
            foreach (var branch in branches)
            {
                _ = BranchTree.Add(Roots, branch);
            }
        };
    }

    /// <inheritdoc/>
    protected override void Clear()
    {
        SelectedNode = null;
        Roots.Clear();
    }

    /// <summary>Checks out the selected branch. The main view model reloads every panel when the command finishes.</summary>
    /// <param name="cancellationToken">Stops the checkout.</param>
    /// <returns>A task that completes when the checkout is done.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private Task CheckoutSelectedAsync(CancellationToken cancellationToken) =>
        ObservableTasks.RunAsync(Repository!.Branches.CheckoutBranch(((BranchLeaf)SelectedNode!).Branch, force: false), cancellationToken);
}
