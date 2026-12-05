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

/// <summary>The stashes panel. Saves the working copy to a stash, and applies, pops or drops saved stashes.</summary>
[DebuggerDisplay("Stashes: {Stashes.Count}")]
public sealed partial class StashesViewModel : RepositoryPanelViewModel
{
    /// <summary>The dialogs used to confirm actions and ask for a message.</summary>
    private readonly DialogInteractions _dialogs;

    /// <summary>Initializes a new instance of the <see cref="StashesViewModel"/> class.</summary>
    /// <param name="output">The output panel that receives errors.</param>
    /// <param name="dialogs">The dialogs used to confirm actions and ask for a message.</param>
    public StashesViewModel(OutputViewModel output, DialogInteractions dialogs)
        : base(output)
    {
        ArgumentNullException.ThrowIfNull(dialogs);

        _dialogs = dialogs;
        var selected = this.WhenAnyValue(static x => x.SelectedStash, static x => x.Repository, static (stash, repository) => stash is not null && repository is not null);
        SaveCommand = ReactiveCommand.CreateFromTask(SaveAsync, this.WhenAnyValue(static x => x.Repository, static (RepositoryDetails? repository) => repository is not null));
        ApplyCommand = ReactiveCommand.CreateFromTask(ApplySelectedAsync, selected);
        PopCommand = ReactiveCommand.CreateFromTask(PopSelectedAsync, selected);
        DropCommand = ReactiveCommand.CreateFromTask(DropSelectedAsync, selected);
        Watch(SaveCommand, ApplyCommand, PopCommand, DropCommand);
    }

    /// <inheritdoc/>
    public override string Title => "Stashes";

    /// <summary>Gets the stashes, newest first.</summary>
    public ObservableCollection<GitStash> Stashes { get; } = [];

    /// <summary>Gets or sets the selected stash.</summary>
    [Reactive]
    public partial GitStash? SelectedStash { get; set; }

    /// <summary>Gets the command that asks for a message, then stashes every change including untracked files.</summary>
    public ReactiveCommand<RxVoid, RxVoid> SaveCommand { get; }

    /// <summary>Gets the command that applies the selected stash and keeps it.</summary>
    public ReactiveCommand<RxVoid, RxVoid> ApplyCommand { get; }

    /// <summary>Gets the command that applies the selected stash and removes it.</summary>
    public ReactiveCommand<RxVoid, RxVoid> PopCommand { get; }

    /// <summary>Gets the command that removes the selected stash without applying it.</summary>
    public ReactiveCommand<RxVoid, RxVoid> DropCommand { get; }

    /// <inheritdoc/>
    protected override async Task<Action> LoadAsync(RepositoryDetails repository, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(repository);

        var stashes = await repository.Stashes.GetStashes().CollectList().LastAsync(cancellationToken).ConfigureAwait(true);
        return () => Replace(Stashes, stashes);
    }

    /// <inheritdoc/>
    protected override void Clear()
    {
        SelectedStash = null;
        Stashes.Clear();
    }

    /// <summary>Asks for a message, then stashes every change.</summary>
    /// <param name="cancellationToken">Stops the command.</param>
    /// <returns>A task that completes when the stash is saved.</returns>
    private async Task SaveAsync(CancellationToken cancellationToken)
    {
        var repository = Repository!;
        var message = await _dialogs.AskTextAsync("Stash changes", "Message for the stash, or leave empty for git's default", string.Empty).ConfigureAwait(true);
        _ = await repository.Stashes.Save(message, includeUntracked: true).LastAsync(cancellationToken).ConfigureAwait(true);
    }

    /// <summary>Applies the selected stash.</summary>
    /// <param name="cancellationToken">Stops the command.</param>
    /// <returns>A task that completes when git has finished.</returns>
    private async Task ApplySelectedAsync(CancellationToken cancellationToken) =>
        _ = await Repository!.Stashes.Apply(SelectedStash!).LastAsync(cancellationToken).ConfigureAwait(true);

    /// <summary>Applies and removes the selected stash.</summary>
    /// <param name="cancellationToken">Stops the command.</param>
    /// <returns>A task that completes when git has finished.</returns>
    private async Task PopSelectedAsync(CancellationToken cancellationToken) =>
        _ = await Repository!.Stashes.Pop(SelectedStash!).LastAsync(cancellationToken).ConfigureAwait(true);

    /// <summary>Asks the user to confirm, then removes the selected stash.</summary>
    /// <param name="cancellationToken">Stops the command.</param>
    /// <returns>A task that completes when the stash is dropped or the user declined.</returns>
    private async Task DropSelectedAsync(CancellationToken cancellationToken)
    {
        var (repository, stash) = (Repository!, SelectedStash!);
        if (await _dialogs.ConfirmAsync($"Drop {stash.Name}? Its changes will be lost.").ConfigureAwait(true))
        {
            _ = await repository.Stashes.Drop(stash).LastAsync(cancellationToken).ConfigureAwait(true);
        }
    }
}
