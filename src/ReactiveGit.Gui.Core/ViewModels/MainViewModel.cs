// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.ObjectModel;
using System.Diagnostics;
using ReactiveGit.Library.GitProcess.Managers;
using ReactiveUI;
using ReactiveUI.Binding;
using ReactiveUI.Primitives;
using ReactiveUI.SourceGenerators;

namespace ReactiveGit.Gui.Core.ViewModels;

/// <summary>The main window: the open repositories, the side panels, and the output panel.</summary>
[DebuggerDisplay("Repositories: {Repositories.Count}")]
public sealed partial class MainViewModel : ReactiveObject, IDisposable
{
    /// <summary>The dialogs used to pick folders and confirm actions.</summary>
    private readonly DialogInteractions _dialogs;

    /// <summary>Initializes a new instance of the <see cref="MainViewModel"/> class.</summary>
    /// <param name="dialogs">The dialogs used to pick folders and confirm actions.</param>
    public MainViewModel(DialogInteractions dialogs)
    {
        ArgumentNullException.ThrowIfNull(dialogs);

        _dialogs = dialogs;
        Output = new();
        Branches = new(Output, dialogs);
        Tags = new(Output, dialogs);
        Remotes = new(Output, dialogs);
        Stashes = new(Output, dialogs);
        RefLog = new(Output, dialogs);
        Panels = [Branches, Tags, Remotes, Stashes, RefLog];

        var hasSelection = this.WhenAnyValue(static x => x.SelectedRepository, static (RepositoryDocumentViewModel? repository) => repository is not null);
        OpenRepositoryCommand = ReactiveCommand.CreateFromTask(OpenRepositoryAsync);
        CreateRepositoryCommand = ReactiveCommand.CreateFromTask(CreateRepositoryAsync);
        CloseRepositoryCommand = ReactiveCommand.Create(CloseSelectedRepository, hasSelection);
        RefreshAllCommand = ReactiveCommand.CreateFromTask(RefreshAllAsync, hasSelection);
        foreach (var errors in new[] { OpenRepositoryCommand.ThrownExceptions, CreateRepositoryCommand.ThrownExceptions, CloseRepositoryCommand.ThrownExceptions, RefreshAllCommand.ThrownExceptions })
        {
            Output.Watch(errors);
        }

        // The side panels follow the selected tab. Each panel then reloads itself when its repository changes.
        _ = this.WhenAnyValue(static x => x.SelectedRepository).Subscribe(ShowInPanels);
    }

    /// <summary>Gets the open repositories.</summary>
    public ObservableCollection<RepositoryDocumentViewModel> Repositories { get; } = [];

    /// <summary>Gets or sets the repository shown in the side panels.</summary>
    [Reactive]
    public partial RepositoryDocumentViewModel? SelectedRepository { get; set; }

    /// <summary>Gets the side panels, in display order.</summary>
    public IReadOnlyList<RepositoryPanelViewModel> Panels { get; }

    /// <summary>Gets the branches panel.</summary>
    public BranchesViewModel Branches { get; }

    /// <summary>Gets the tags panel.</summary>
    public TagsViewModel Tags { get; }

    /// <summary>Gets the remotes panel.</summary>
    public RemotesViewModel Remotes { get; }

    /// <summary>Gets the stashes panel.</summary>
    public StashesViewModel Stashes { get; }

    /// <summary>Gets the reflog panel.</summary>
    public RefLogViewModel RefLog { get; }

    /// <summary>Gets the output panel.</summary>
    public OutputViewModel Output { get; }

    /// <summary>Gets the command that asks for a folder and opens the repository in it.</summary>
    public ReactiveCommand<RxVoid, RxVoid> OpenRepositoryCommand { get; }

    /// <summary>Gets the command that asks for a folder and creates a new repository in it.</summary>
    public ReactiveCommand<RxVoid, RxVoid> CreateRepositoryCommand { get; }

    /// <summary>Gets the command that closes the selected repository.</summary>
    public ReactiveCommand<RxVoid, RxVoid> CloseRepositoryCommand { get; }

    /// <summary>Gets the command that reloads the history and every side panel.</summary>
    public ReactiveCommand<RxVoid, RxVoid> RefreshAllCommand { get; }

    /// <summary>Opens a repository, or selects it when it is already open.</summary>
    /// <param name="path">The working tree folder.</param>
    /// <returns><see langword="true"/> when the repository is open; <see langword="false"/> when the folder is not a git repository.</returns>
    public bool OpenRepository(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        var fullPath = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
        foreach (var existing in Repositories)
        {
            if (!string.Equals(existing.Details.Path, fullPath, StringComparison.Ordinal))
            {
                continue;
            }

            SelectedRepository = existing;
            return true;
        }

        // A .git folder for a normal clone, a .git file for a linked worktree or submodule checkout.
        var gitPath = Path.Combine(fullPath, ".git");
        if (!Directory.Exists(gitPath) && !File.Exists(gitPath))
        {
            Output.Append($"error: '{fullPath}' is not a git repository.");
            return false;
        }

        var document = new RepositoryDocumentViewModel(new(fullPath), Output, _dialogs);
        Repositories.Add(document);
        SelectedRepository = document;
        return true;
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        SelectedRepository = null;
        foreach (var document in Repositories)
        {
            document.Dispose();
        }

        Repositories.Clear();
    }

    /// <summary>Asks for a folder and opens it.</summary>
    /// <param name="cancellationToken">Not used; the dialog cannot be cancelled from code.</param>
    /// <returns>A task that completes when the repository is open or the dialog is cancelled.</returns>
    private async Task OpenRepositoryAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (await _dialogs.SelectFolder.Handle("Open repository").ConfigureAwait(true) is { } path)
        {
            _ = OpenRepository(path);
        }
    }

    /// <summary>Asks for a folder, runs <c>git init</c> in it, and opens it.</summary>
    /// <param name="cancellationToken">Stops <c>git init</c>.</param>
    /// <returns>A task that completes when the repository is open or the dialog is cancelled.</returns>
    private async Task CreateRepositoryAsync(CancellationToken cancellationToken)
    {
        if (await _dialogs.SelectFolder.Handle("Create repository").ConfigureAwait(true) is not { } path)
        {
            return;
        }

        _ = Directory.CreateDirectory(path);
        using (var process = new GitProcessManager(path))
        {
            _ = await new RepositoryCreator(_ => process).CreateRepository(path).LastAsync(cancellationToken).ConfigureAwait(true);
        }

        _ = OpenRepository(path);
    }

    /// <summary>Closes the selected repository and selects the last one still open.</summary>
    private void CloseSelectedRepository()
    {
        var document = SelectedRepository!;
        _ = Repositories.Remove(document);
        SelectedRepository = Repositories.Count > 0 ? Repositories[^1] : null;
        document.Dispose();
    }

    /// <summary>Reloads the history and every side panel.</summary>
    /// <param name="cancellationToken">Stops the reload.</param>
    /// <returns>A task that completes when everything is reloaded.</returns>
    private async Task RefreshAllAsync(CancellationToken cancellationToken)
    {
        if (SelectedRepository is { } document)
        {
            await document.RefreshAsync(cancellationToken).ConfigureAwait(true);
        }

        foreach (var panel in Panels)
        {
            await panel.RefreshAsync(cancellationToken).ConfigureAwait(true);
        }
    }

    /// <summary>Points the side panels at a repository, which makes them reload.</summary>
    /// <param name="document">The repository, or <see langword="null"/> to empty the panels.</param>
    private void ShowInPanels(RepositoryDocumentViewModel? document)
    {
        foreach (var panel in Panels)
        {
            panel.Repository = document?.Details;
        }
    }
}
