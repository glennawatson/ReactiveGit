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

/// <summary>The remotes panel. Lists the remotes, with commands to add, remove and fetch them.</summary>
[DebuggerDisplay("Remotes: {Remotes.Count}")]
public sealed partial class RemotesViewModel : RepositoryPanelViewModel
{
    /// <summary>The dialogs used to confirm actions and ask for names.</summary>
    private readonly DialogInteractions _dialogs;

    /// <summary>Initializes a new instance of the <see cref="RemotesViewModel"/> class.</summary>
    /// <param name="output">The output panel that receives errors.</param>
    /// <param name="dialogs">The dialogs used to confirm actions and ask for names.</param>
    public RemotesViewModel(OutputViewModel output, DialogInteractions dialogs)
        : base(output)
    {
        ArgumentNullException.ThrowIfNull(dialogs);

        _dialogs = dialogs;
        var selected = this.WhenAnyValue(static x => x.SelectedRemote, static x => x.Repository, static (remote, repository) => remote is not null && repository is not null);
        AddRemoteCommand = ReactiveCommand.CreateFromTask(AddRemoteAsync, this.WhenAnyValue(static x => x.Repository, static (RepositoryDetails? repository) => repository is not null));
        RemoveRemoteCommand = ReactiveCommand.CreateFromTask(RemoveSelectedAsync, selected);
        FetchRemoteCommand = ReactiveCommand.CreateFromTask(FetchSelectedAsync, selected);
        Watch(AddRemoteCommand, RemoveRemoteCommand, FetchRemoteCommand);
    }

    /// <inheritdoc/>
    public override string Title => "Remotes";

    /// <summary>Gets the remotes.</summary>
    public ObservableCollection<GitRemote> Remotes { get; } = [];

    /// <summary>Gets or sets the selected remote.</summary>
    [Reactive]
    public partial GitRemote? SelectedRemote { get; set; }

    /// <summary>Gets the command that asks for a name and URL, then adds a remote.</summary>
    public ReactiveCommand<RxVoid, RxVoid> AddRemoteCommand { get; }

    /// <summary>Gets the command that removes the selected remote.</summary>
    public ReactiveCommand<RxVoid, RxVoid> RemoveRemoteCommand { get; }

    /// <summary>Gets the command that fetches the selected remote and prunes deleted branches.</summary>
    public ReactiveCommand<RxVoid, RxVoid> FetchRemoteCommand { get; }

    /// <inheritdoc/>
    protected override async Task<Action> LoadAsync(RepositoryDetails repository, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(repository);

        var remotes = await repository.Remotes.GetRemotes().CollectList().LastAsync(cancellationToken).ConfigureAwait(true);
        return () => Replace(Remotes, remotes);
    }

    /// <inheritdoc/>
    protected override void Clear()
    {
        SelectedRemote = null;
        Remotes.Clear();
    }

    /// <summary>Asks for a name and a URL, then adds the remote.</summary>
    /// <param name="cancellationToken">Stops the command.</param>
    /// <returns>A task that completes when the remote exists or the user cancelled.</returns>
    private async Task AddRemoteAsync(CancellationToken cancellationToken)
    {
        var repository = Repository!;
        if (await _dialogs.AskTextAsync("Add remote", "Name of the remote", Remotes.Count == 0 ? "origin" : string.Empty).ConfigureAwait(true) is { } name
            && await _dialogs.AskTextAsync("Add remote", $"URL of {name}", string.Empty).ConfigureAwait(true) is { } url)
        {
            _ = await repository.Remotes.AddRemote(name, url).LastAsync(cancellationToken).ConfigureAwait(true);
        }
    }

    /// <summary>Asks the user to confirm, then removes the selected remote and its remote branches.</summary>
    /// <param name="cancellationToken">Stops the command.</param>
    /// <returns>A task that completes when the remote is removed or the user declined.</returns>
    private async Task RemoveSelectedAsync(CancellationToken cancellationToken)
    {
        var (repository, remote) = (Repository!, SelectedRemote!);
        if (await _dialogs.ConfirmAsync($"Remove the remote {remote.Name} and its remote branches?").ConfigureAwait(true))
        {
            _ = await repository.Remotes.RemoveRemote(remote.Name).LastAsync(cancellationToken).ConfigureAwait(true);
        }
    }

    /// <summary>Fetches the selected remote.</summary>
    /// <param name="cancellationToken">Stops the fetch.</param>
    /// <returns>A task that completes when the fetch is done.</returns>
    private async Task FetchSelectedAsync(CancellationToken cancellationToken) =>
        _ = await Repository!.Remotes.Fetch(SelectedRemote!.Name, prune: true).LastAsync(cancellationToken).ConfigureAwait(true);
}
