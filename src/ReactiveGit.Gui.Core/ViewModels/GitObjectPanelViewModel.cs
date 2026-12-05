// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Runtime.CompilerServices;
using ReactiveGit.Library.Core.Model;
using ReactiveUI;
using ReactiveUI.Binding;
using ReactiveUI.Primitives;
using ReactiveUI.SourceGenerators;

namespace ReactiveGit.Gui.Core.ViewModels;

/// <summary>A panel listing commits, tags or reflog entries, with actions to reset to or check out the selected one.</summary>
[DebuggerDisplay("{Title,nq}")]
public abstract partial class GitObjectPanelViewModel : RepositoryPanelViewModel
{
    /// <summary>The dialogs used to confirm a reset.</summary>
    private readonly DialogInteractions _dialogs;

    /// <summary>Initializes a new instance of the <see cref="GitObjectPanelViewModel"/> class.</summary>
    /// <param name="output">The output panel that receives errors.</param>
    /// <param name="dialogs">The dialogs used to confirm a reset.</param>
    protected GitObjectPanelViewModel(OutputViewModel output, DialogInteractions dialogs)
        : base(output)
    {
        ArgumentNullException.ThrowIfNull(dialogs);

        _dialogs = dialogs;
        var canAct = this.WhenAnyValue(static x => x.SelectedObject, static x => x.Repository, static (target, repository) => target is not null && repository is not null);

        ResetCommand = ReactiveCommand.CreateFromTask<ResetMode>(ResetSelectedAsync, canAct);
        CheckoutCommand = ReactiveCommand.CreateFromTask<bool>(CheckoutSelectedAsync, canAct);
        output.Watch(ResetCommand.ThrownExceptions);
        output.Watch(CheckoutCommand.ThrownExceptions);

        Actions =
        [
            new(
                "Reset",
                null,
                null,
                [
                    new("Hard: discard all changes", ResetCommand, ResetMode.Hard, []),
                    new("Mixed: keep changes, unstage them", ResetCommand, ResetMode.Mixed, []),
                    new("Soft: keep changes staged", ResetCommand, ResetMode.Soft, []),
                ]),
            new("Check out", CheckoutCommand, false, []),
            new("Check out, discarding changes", CheckoutCommand, true, []),
        ];

        RepositoryChanged = ResetCommand.Merge(CheckoutCommand);
    }

    /// <summary>Gets the command that resets the current branch to the selected item.</summary>
    public ReactiveCommand<ResetMode, RxVoid> ResetCommand { get; }

    /// <summary>Gets the command that checks out the selected item. The parameter says whether to discard local changes.</summary>
    public ReactiveCommand<bool, RxVoid> CheckoutCommand { get; }

    /// <summary>Gets the menu of actions for the selected item.</summary>
    public IReadOnlyList<GitObjectAction> Actions { get; }

    /// <summary>Gets or sets the selected commit, tag or reflog entry.</summary>
    [Reactive]
    public partial IGitIdObject? SelectedObject { get; set; }

    /// <summary>Gets a sequence that signals after an action changes the repository.</summary>
    public IObservable<RxVoid> RepositoryChanged { get; }

    /// <summary>Asks the user to confirm, then resets the current branch to the selected item.</summary>
    /// <param name="mode">The reset mode.</param>
    /// <param name="cancellationToken">Stops the reset.</param>
    /// <returns>A task that completes when the reset is done or declined.</returns>
    private async Task ResetSelectedAsync(ResetMode mode, CancellationToken cancellationToken)
    {
        var (repository, target) = (Repository!, SelectedObject!);
        var question = $"Reset the current branch to {target.ShaShort} with a {mode.ToString().ToLowerInvariant()} reset?";
        if (await _dialogs.Confirm.Handle(question).ConfigureAwait(true))
        {
            await ObservableTasks.RunAsync(repository.GitObjects.Reset(target, mode), cancellationToken).ConfigureAwait(true);
        }
    }

    /// <summary>Checks out the selected item.</summary>
    /// <param name="force">Whether to discard local changes.</param>
    /// <param name="cancellationToken">Stops the checkout.</param>
    /// <returns>A task that completes when the checkout is done.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private Task CheckoutSelectedAsync(bool force, CancellationToken cancellationToken) =>
        ObservableTasks.RunAsync(Repository!.GitObjects.Checkout(SelectedObject!, force), cancellationToken);
}
