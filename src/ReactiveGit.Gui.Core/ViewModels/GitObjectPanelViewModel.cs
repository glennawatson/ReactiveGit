// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using ReactiveGit.Library.Core.Model;
using ReactiveUI;
using ReactiveUI.Binding;
using ReactiveUI.Primitives;
using ReactiveUI.SourceGenerators;

namespace ReactiveGit.Gui.Core.ViewModels;

/// <summary>A panel listing commits, tags or reflog entries, with actions that act on the selected one.</summary>
[DebuggerDisplay("{Title,nq}")]
public abstract partial class GitObjectPanelViewModel : RepositoryPanelViewModel
{
    /// <summary>Initializes a new instance of the <see cref="GitObjectPanelViewModel"/> class.</summary>
    /// <param name="output">The output panel that receives errors.</param>
    /// <param name="dialogs">The dialogs used to confirm actions and ask for names.</param>
    protected GitObjectPanelViewModel(OutputViewModel output, DialogInteractions dialogs)
        : base(output)
    {
        ArgumentNullException.ThrowIfNull(dialogs);

        Dialogs = dialogs;
        CanActOnSelection = this.WhenAnyValue(static x => x.SelectedObject, static x => x.Repository, static (target, repository) => target is not null && repository is not null);

        ResetCommand = ReactiveCommand.CreateFromTask<ResetMode>(ResetSelectedAsync, CanActOnSelection);
        CheckoutCommand = ReactiveCommand.CreateFromTask<bool>(CheckoutSelectedAsync, CanActOnSelection);
        CreateBranchHereCommand = ReactiveCommand.CreateFromTask(CreateBranchHereAsync, CanActOnSelection);
        CreateTagHereCommand = ReactiveCommand.CreateFromTask(CreateTagHereAsync, CanActOnSelection);
        Watch(ResetCommand, CheckoutCommand, CreateBranchHereCommand, CreateTagHereCommand);

        Actions =
        [
            new("Check out", CheckoutCommand, false, []),
            new("Check out, discarding changes", CheckoutCommand, true, []),
            new("New branch here...", CreateBranchHereCommand, null, []),
            new("New tag here...", CreateTagHereCommand, null, []),
            new(
                "Reset current branch here",
                null,
                null,
                [
                    new("Hard: discard all changes", ResetCommand, ResetMode.Hard, []),
                    new("Mixed: keep changes, unstage them", ResetCommand, ResetMode.Mixed, []),
                    new("Soft: keep changes staged", ResetCommand, ResetMode.Soft, []),
                ]),
        ];
    }

    /// <summary>Gets the command that resets the current branch to the selected item.</summary>
    public ReactiveCommand<ResetMode, RxVoid> ResetCommand { get; }

    /// <summary>Gets the command that checks out the selected item. The parameter says whether to discard local changes.</summary>
    public ReactiveCommand<bool, RxVoid> CheckoutCommand { get; }

    /// <summary>Gets the command that asks for a name and creates a branch at the selected item.</summary>
    public ReactiveCommand<RxVoid, RxVoid> CreateBranchHereCommand { get; }

    /// <summary>Gets the command that asks for a name and creates a tag at the selected item.</summary>
    public ReactiveCommand<RxVoid, RxVoid> CreateTagHereCommand { get; }

    /// <summary>Gets the menu of actions for the selected item.</summary>
    public IReadOnlyList<GitObjectAction> Actions { get; protected init; }

    /// <summary>Gets or sets the selected commit, tag or reflog entry.</summary>
    [Reactive]
    public partial IGitIdObject? SelectedObject { get; set; }

    /// <summary>Gets the dialogs used to confirm actions and ask for names.</summary>
    protected DialogInteractions Dialogs { get; }

    /// <summary>Gets a sequence that says whether an item is selected in an open repository.</summary>
    protected IObservable<bool> CanActOnSelection { get; }

    /// <summary>Asks the user to confirm, then resets the current branch to the selected item.</summary>
    /// <param name="mode">The reset mode.</param>
    /// <param name="cancellationToken">Stops the reset.</param>
    /// <returns>A task that completes when the reset is done or declined.</returns>
    private async Task ResetSelectedAsync(ResetMode mode, CancellationToken cancellationToken)
    {
        var (repository, target) = (Repository!, SelectedObject!);
        var question = $"Reset the current branch to {target.ShaShort} with a {mode.ToString().ToLowerInvariant()} reset?";
        if (await Dialogs.ConfirmAsync(question).ConfigureAwait(true))
        {
            _ = await repository.GitObjects.Reset(target, mode).LastAsync(cancellationToken).ConfigureAwait(true);
        }
    }

    /// <summary>Checks out the selected item.</summary>
    /// <param name="force">Whether to discard local changes.</param>
    /// <param name="cancellationToken">Stops the checkout.</param>
    /// <returns>A task that completes when the checkout is done.</returns>
    private async Task CheckoutSelectedAsync(bool force, CancellationToken cancellationToken) =>
        _ = await Repository!.GitObjects.Checkout(SelectedObject!, force).LastAsync(cancellationToken).ConfigureAwait(true);

    /// <summary>Asks for a branch name, then creates and checks out a branch at the selected item.</summary>
    /// <param name="cancellationToken">Stops the command.</param>
    /// <returns>A task that completes when the branch exists or the user cancelled.</returns>
    private async Task CreateBranchHereAsync(CancellationToken cancellationToken)
    {
        var (repository, target) = (Repository!, SelectedObject!);
        if (await Dialogs.AskTextAsync("New branch", $"Name of the new branch at {target.ShaShort}", string.Empty).ConfigureAwait(true) is { } name)
        {
            _ = await repository.Branches.CreateBranch(name, target, checkout: true).LastAsync(cancellationToken).ConfigureAwait(true);
        }
    }

    /// <summary>Asks for a tag name, then creates a lightweight tag at the selected item.</summary>
    /// <param name="cancellationToken">Stops the command.</param>
    /// <returns>A task that completes when the tag exists or the user cancelled.</returns>
    private async Task CreateTagHereAsync(CancellationToken cancellationToken)
    {
        var (repository, target) = (Repository!, SelectedObject!);
        if (await Dialogs.AskTextAsync("New tag", $"Name of the new tag at {target.ShaShort}", string.Empty).ConfigureAwait(true) is { } name)
        {
            _ = await repository.Tags.CreateTag(name, target, message: null).LastAsync(cancellationToken).ConfigureAwait(true);
        }
    }
}
