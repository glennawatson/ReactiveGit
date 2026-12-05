// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using ReactiveGit.Gui.Core.Models;
using ReactiveGit.Library.Core.Model;
using ReactiveUI;
using ReactiveUI.Binding;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Signals;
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
        ArgumentNullException.ThrowIfNull(output);
        SelectedMessage = string.Empty;

        // SwitchTo drops the message load for a commit the user has already moved past, so a slow read can never
        // overwrite the message of the commit selected after it.
        _ = this.WhenAnyValue(static x => x.SelectedObject, static target => target as GitCommit)
            .Map(commit => commit is null ? Signal.Emit(string.Empty) : ReadMessage(commit, output))
            .SwitchTo()
            .ObserveOn(RxSchedulers.MainThreadScheduler)
            .Subscribe(new ActionObserver<string>(message => SelectedMessage = message));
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

    /// <summary>Reads the full message of a commit, reporting a failure to the output panel instead of ending the selection pipeline.</summary>
    /// <param name="commit">The commit.</param>
    /// <param name="output">The output panel that receives errors.</param>
    /// <returns>A sequence that emits the message, or an empty message when git fails.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static IObservable<string> ReadMessage(GitCommit commit, OutputViewModel output) =>
        commit.MessageLong
            .Take(1)
            .Recover(error =>
            {
                output.AppendError(error);
                return Signal.Emit(string.Empty);
            });
}
