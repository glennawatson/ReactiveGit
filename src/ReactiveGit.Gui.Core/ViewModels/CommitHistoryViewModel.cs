// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using ReactiveGit.Gui.Core.Models;
using ReactiveGit.Gui.Core.Models.Diffs;
using ReactiveGit.Gui.Core.Models.Graph;
using ReactiveGit.Library.Core.Model;
using ReactiveUI;
using ReactiveUI.Binding;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Signals;
using ReactiveUI.SourceGenerators;

namespace ReactiveGit.Gui.Core.ViewModels;

/// <summary>The commit history with its graph, and the message, changed files and diff of the selected commit.</summary>
[DebuggerDisplay("History: {Rows.Count}")]
public sealed partial class CommitHistoryViewModel : GitObjectPanelViewModel
{
    /// <summary>The most commits loaded at once. Larger histories show the newest commits; the list is virtualised.</summary>
    internal const int PageSize = 2000;

    /// <summary>Initializes a new instance of the <see cref="CommitHistoryViewModel"/> class.</summary>
    /// <param name="output">The output panel that receives errors.</param>
    /// <param name="dialogs">The dialogs used to confirm actions and ask for names.</param>
    public CommitHistoryViewModel(OutputViewModel output, DialogInteractions dialogs)
        : base(output, dialogs)
    {
        SelectedMessage = string.Empty;
        SelectedDiff = UnifiedDiff.Empty;

        CherryPickCommand = ReactiveCommand.CreateFromTask(CherryPickSelectedAsync, CanActOnSelection);
        RevertCommand = ReactiveCommand.CreateFromTask(RevertSelectedAsync, CanActOnSelection);
        ShowFileHistoryCommand = ReactiveCommand.Create(() => SelectedFile!.Path, this.WhenAnyValue(static x => x.SelectedFile, static (GitChangedFile? file) => file is not null));
        Watch(CherryPickCommand, RevertCommand);
        Actions =
        [
            .. Actions,
            new("Cherry-pick onto current branch", CherryPickCommand, null, []),
            new("Revert", RevertCommand, null, []),
        ];

        // The list binds to rows; the actions act on the commit inside the selected row.
        _ = this.WhenAnyValue(static x => x.SelectedRow).Subscribe(row => SelectedObject = row?.Commit);

        // Switching branches mode reloads the list.
        _ = this.WhenAnyValue(static x => x.ShowAllBranches).Skip(1).Subscribe(_ => RefreshCommand.Execute().Subscribe(static _ => { }, static _ => { }));

        // SwitchTo drops the details of a commit the user has already moved past, so a slow read can never overwrite
        // the details of the commit selected after it. CombineLatest waits for both the message and the file list.
        _ = this.WhenAnyValue(static x => x.SelectedObject, static target => target as GitCommit)
            .Map(commit => commit is null || Repository is not { } repository ? Signal.Emit(CommitDetails.Empty) : ReadDetails(repository, commit))
            .SwitchTo()
            .ObserveOn(RxSchedulers.MainThreadScheduler)
            .Subscribe(ShowDetails);

        _ = this.WhenAnyValue(static x => x.SelectedObject, static x => x.SelectedFile, static (target, file) => (Commit: target as GitCommit, File: file))
            .Map(selection => selection.Commit is null || selection.File is null || Repository is not { } repository
                ? Signal.Emit(UnifiedDiff.Empty)
                : ReadDiff(repository, selection.Commit, selection.File.Path))
            .SwitchTo()
            .ObserveOn(RxSchedulers.MainThreadScheduler)
            .Subscribe(diff => SelectedDiff = diff);
    }

    /// <inheritdoc/>
    public override string Title => "History";

    /// <summary>Gets the rows, newest first.</summary>
    public ObservableCollection<CommitRow> Rows { get; } = [];

    /// <summary>Gets the files changed by the selected commit.</summary>
    public ObservableCollection<GitChangedFile> ChangedFiles { get; } = [];

    /// <summary>Gets the command that applies the selected commit on top of the current branch.</summary>
    public ReactiveCommand<RxVoid, RxVoid> CherryPickCommand { get; }

    /// <summary>Gets the command that adds a commit undoing the selected commit.</summary>
    public ReactiveCommand<RxVoid, RxVoid> RevertCommand { get; }

    /// <summary>Gets the command that asks to show the history and blame of the selected changed file. It emits the file path.</summary>
    public ReactiveCommand<RxVoid, string> ShowFileHistoryCommand { get; }

    /// <summary>Gets or sets the selected row.</summary>
    [Reactive]
    public partial CommitRow? SelectedRow { get; set; }

    /// <summary>Gets or sets a value indicating whether every branch and tag is shown, rather than only the current branch.</summary>
    [Reactive]
    public partial bool ShowAllBranches { get; set; }

    /// <summary>Gets or sets the checked-out branch.</summary>
    [Reactive]
    public partial GitBranch? Branch { get; set; }

    /// <summary>Gets or sets the full message of the selected commit.</summary>
    [Reactive]
    public partial string SelectedMessage { get; set; }

    /// <summary>Gets or sets the selected changed file.</summary>
    [Reactive]
    public partial GitChangedFile? SelectedFile { get; set; }

    /// <summary>Gets or sets the diff of the selected file in the selected commit.</summary>
    [Reactive]
    public partial UnifiedDiff SelectedDiff { get; set; }

    /// <inheritdoc/>
    protected override async Task<Action> LoadAsync(RepositoryDetails repository, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(repository);

        var branch = await repository.Branches.CurrentBranch.FirstOrDefaultAsync(cancellationToken).ConfigureAwait(true);
        var options = GitLogOptions.TopologicalOrder | GitLogOptions.IncludeMerges | (ShowAllBranches ? GitLogOptions.AllReferences : GitLogOptions.None);
        var commits = await repository.Branches.GetCommitsForBranch(branch, 0, PageSize, options).CollectList().LastAsync(cancellationToken).ConfigureAwait(true);
        var remotes = await repository.Remotes.GetRemotes().Map(static remote => remote.Name).CollectList().LastAsync(cancellationToken).ConfigureAwait(true);
        var rows = CommitRow.Build(commits, remotes);
        return () =>
        {
            var selectedSha = SelectedRow?.Commit.Sha;
            Branch = branch;
            Replace(Rows, rows);
            SelectedRow = selectedSha is null ? null : FindRow(selectedSha);
        };
    }

    /// <inheritdoc/>
    protected override void Clear()
    {
        SelectedRow = null;
        Branch = null;
        Rows.Clear();
    }

    /// <summary>Reads the message and changed files of a commit, reporting a failure to the output panel instead of ending the selection pipeline.</summary>
    /// <param name="repository">The repository.</param>
    /// <param name="commit">The commit.</param>
    /// <returns>A sequence that emits the details once.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private IObservable<CommitDetails> ReadDetails(RepositoryDetails repository, GitCommit commit) =>
        commit.MessageLong
            .Take(1)
            .CombineLatest(repository.History.GetChangedFiles(commit).CollectList(), static (message, files) => new CommitDetails(message, files))
            .Recover(error =>
            {
                Output.AppendError(error);
                return Signal.Emit(CommitDetails.Empty);
            });

    /// <summary>Reads the diff of one file in a commit.</summary>
    /// <param name="repository">The repository.</param>
    /// <param name="commit">The commit.</param>
    /// <param name="path">The file path.</param>
    /// <returns>A sequence that emits the parsed diff once.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private IObservable<UnifiedDiff> ReadDiff(RepositoryDetails repository, GitCommit commit, string path) =>
        repository.History.GetCommitDiff(commit, path)
            .CollectList()
            .Map(UnifiedDiff.Parse)
            .Recover(error =>
            {
                Output.AppendError(error);
                return Signal.Emit(UnifiedDiff.Empty);
            });

    /// <summary>Shows the details of the selected commit and selects its first file.</summary>
    /// <param name="details">The details.</param>
    private void ShowDetails(CommitDetails details)
    {
        SelectedMessage = details.Message;
        Replace(ChangedFiles, details.Files);
        SelectedFile = ChangedFiles.Count > 0 ? ChangedFiles[0] : null;
    }

    /// <summary>Finds the row of a commit.</summary>
    /// <param name="sha">The commit SHA.</param>
    /// <returns>The row, or <see langword="null"/> when the commit is no longer listed.</returns>
    private CommitRow? FindRow(string sha)
    {
        foreach (var row in Rows)
        {
            if (string.Equals(row.Commit.Sha, sha, StringComparison.Ordinal))
            {
                return row;
            }
        }

        return null;
    }

    /// <summary>Applies the selected commit on top of the current branch.</summary>
    /// <param name="cancellationToken">Stops the command.</param>
    /// <returns>A task that completes when git has finished.</returns>
    private async Task CherryPickSelectedAsync(CancellationToken cancellationToken) =>
        _ = await Repository!.Merges.CherryPick(SelectedObject!).LastAsync(cancellationToken).ConfigureAwait(true);

    /// <summary>Asks the user to confirm, then adds a commit that undoes the selected commit.</summary>
    /// <param name="cancellationToken">Stops the command.</param>
    /// <returns>A task that completes when git has finished or the user declined.</returns>
    private async Task RevertSelectedAsync(CancellationToken cancellationToken)
    {
        var (repository, target) = (Repository!, SelectedObject!);
        if (await Dialogs.ConfirmAsync($"Add a commit that reverts {target.ShaShort}?").ConfigureAwait(true))
        {
            _ = await repository.Merges.Revert(target).LastAsync(cancellationToken).ConfigureAwait(true);
        }
    }

    /// <summary>The message and changed files of one commit.</summary>
    /// <param name="Message">The full message.</param>
    /// <param name="Files">The changed files.</param>
    private sealed record CommitDetails(string Message, IList<GitChangedFile> Files)
    {
        /// <summary>The details shown when no commit is selected.</summary>
        public static readonly CommitDetails Empty = new(string.Empty, []);
    }
}
