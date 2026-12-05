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

/// <summary>The commit history of the current branch, with the full message of the selected commit.</summary>
[DebuggerDisplay("History: {Commits.Count}")]
public sealed partial class CommitHistoryViewModel : GitObjectPanelViewModel
{
    /// <summary>The most commits loaded at once. Larger histories show the newest commits.</summary>
    internal const int PageSize = 1000;

    /// <summary>Initializes a new instance of the <see cref="CommitHistoryViewModel"/> class.</summary>
    /// <param name="output">The output panel that receives errors.</param>
    /// <param name="dialogs">The dialogs used to confirm a reset.</param>
    public CommitHistoryViewModel(OutputViewModel output, DialogInteractions dialogs)
        : base(output, dialogs)
    {
        SelectedMessage = string.Empty;
        LoadMessageCommand = ReactiveCommand.CreateFromTask<GitCommit?>(LoadMessageAsync);
        output.Watch(LoadMessageCommand.ThrownExceptions);
        _ = this.WhenAnyValue(static x => x.SelectedObject, static target => target as GitCommit).InvokeCommand(LoadMessageCommand);
    }

    /// <inheritdoc/>
    public override string Title => "History";

    /// <summary>Gets the commits, newest first.</summary>
    public ObservableCollection<GitCommit> Commits { get; } = [];

    /// <summary>Gets or sets the checked-out branch whose history is shown.</summary>
    [Reactive]
    public partial GitBranch? Branch { get; set; }

    /// <summary>Gets or sets the full message of the selected commit.</summary>
    [Reactive]
    public partial string SelectedMessage { get; set; }

    /// <summary>Gets the command that loads the full message of a commit into <see cref="SelectedMessage"/>.</summary>
    public ReactiveCommand<GitCommit?, RxVoid> LoadMessageCommand { get; }

    /// <inheritdoc/>
    protected override async Task<Action> LoadAsync(RepositoryDetails repository, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(repository);
        var branch = await ObservableTasks.FirstOrDefaultAsync(repository.Branches.CurrentBranch, cancellationToken).ConfigureAwait(true);
        var commits = await ObservableTasks.ToListAsync(
            repository.Branches.GetCommitsForBranch(branch, 0, PageSize, GitLogOptions.TopologicalOrder | GitLogOptions.IncludeMerges),
            cancellationToken).ConfigureAwait(true);
        return () =>
        {
            SelectedObject = null;
            Branch = branch;
            Replace(Commits, commits);
        };
    }

    /// <inheritdoc/>
    protected override void Clear()
    {
        SelectedObject = null;
        Commits.Clear();
    }

    /// <summary>Loads the full message of a commit.</summary>
    /// <param name="commit">The commit, or <see langword="null"/> to clear the message.</param>
    /// <param name="cancellationToken">Stops the load.</param>
    /// <returns>A task that completes when the message is shown.</returns>
    private async Task LoadMessageAsync(GitCommit? commit, CancellationToken cancellationToken) =>
        SelectedMessage = commit is null
            ? string.Empty
            : await ObservableTasks.FirstOrDefaultAsync(commit.MessageLong, cancellationToken).ConfigureAwait(true) ?? string.Empty;
}
