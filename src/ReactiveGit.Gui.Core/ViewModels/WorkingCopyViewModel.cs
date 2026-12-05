// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.ObjectModel;
using System.Diagnostics;
using ReactiveGit.Gui.Core.Models;
using ReactiveGit.Gui.Core.Models.Diffs;
using ReactiveGit.Library.Core.Model;
using ReactiveUI;
using ReactiveUI.Binding;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Signals;
using ReactiveUI.SourceGenerators;

namespace ReactiveGit.Gui.Core.ViewModels;

/// <summary>
/// The working copy: staged and unstaged files, the diff of the selected file, staging by file or by hunk, and the
/// commit message. It reloads whenever the working tree or the staging area changes, inside or outside the app.
/// </summary>
[DebuggerDisplay("Staged: {Staged.Count}, unstaged: {Unstaged.Count}")]
public sealed partial class WorkingCopyViewModel : RepositoryPanelViewModel
{
    /// <summary>The dialogs used to confirm discarding changes.</summary>
    private readonly DialogInteractions _dialogs;

    /// <summary>Initializes a new instance of the <see cref="WorkingCopyViewModel"/> class.</summary>
    /// <param name="output">The output panel that receives errors.</param>
    /// <param name="dialogs">The dialogs used to confirm discarding changes.</param>
    public WorkingCopyViewModel(OutputViewModel output, DialogInteractions dialogs)
        : base(output, static repository => repository.WorkingTreeChanged)
    {
        ArgumentNullException.ThrowIfNull(dialogs);

        _dialogs = dialogs;
        CommitMessage = string.Empty;
        Diff = UnifiedDiff.Empty;
        SelectedHunk = -1;

        var hasRepository = this.WhenAnyValue(static x => x.Repository, static (RepositoryDetails? repository) => repository is not null);
        var hasUnstagedSelection = this.WhenAnyValue(static x => x.SelectedUnstaged, static (GitFileStatus? file) => file is not null);
        var hasStagedSelection = this.WhenAnyValue(static x => x.SelectedStaged, static (GitFileStatus? file) => file is not null);
        var hasHunk = this.WhenAnyValue(static x => x.SelectedHunk, static x => x.Diff, static (hunk, diff) => hunk >= 0 && hunk < diff.HunkCount);
        var canCommit = this.WhenAnyValue(
            static x => x.CommitMessage,
            static x => x.HasStagedChanges,
            static x => x.Amend,
            static (message, staged, amend) => !string.IsNullOrWhiteSpace(message) && (staged || amend));

        StageCommand = ReactiveCommand.CreateFromTask(StageSelectedAsync, hasUnstagedSelection);
        StageAllCommand = ReactiveCommand.CreateFromTask(StageAllAsync, hasRepository);
        UnstageCommand = ReactiveCommand.CreateFromTask(UnstageSelectedAsync, hasStagedSelection);
        DiscardCommand = ReactiveCommand.CreateFromTask(DiscardSelectedAsync, hasUnstagedSelection);
        StageHunkCommand = ReactiveCommand.CreateFromTask(StageHunkAsync, hasHunk);
        DiscardHunkCommand = ReactiveCommand.CreateFromTask(DiscardHunkAsync, hasHunk);
        CommitCommand = ReactiveCommand.CreateFromTask(CommitAsync, canCommit);
        AbortMergeCommand = ReactiveCommand.CreateFromTask(AbortMergeAsync, this.WhenAnyValue(static x => x.IsMerging));
        ShowFileHistoryCommand = ReactiveCommand.Create(
            () => (SelectedStaged ?? SelectedUnstaged)!.Path,
            this.WhenAnyValue(static x => x.SelectedStaged, static x => x.SelectedUnstaged, static (staged, unstaged) => staged is not null || unstaged is not null));
        Watch(StageCommand, StageAllCommand, UnstageCommand, DiscardCommand, StageHunkCommand, DiscardHunkCommand, CommitCommand, AbortMergeCommand);

        // Only one list has a selection at a time, so the diff and the hunk commands always mean one file.
        _ = this.WhenAnyValue(static x => x.SelectedStaged).Keep(static file => file is not null).Subscribe(_ => SelectedUnstaged = null);
        _ = this.WhenAnyValue(static x => x.SelectedUnstaged).Keep(static file => file is not null).Subscribe(_ => SelectedStaged = null);

        // Read the diff of the selected file whenever the selection moves or the files reload; LoadCount changes on
        // every load, so an edited file whose status did not change is still read again. SwitchTo cancels the read
        // for a file the user has already left.
        _ = this.WhenAnyValue(static x => x.SelectedStaged, static x => x.SelectedUnstaged, static x => x.LoadCount, static (staged, unstaged, _) => (Staged: staged, Unstaged: unstaged))
            .Map(selection => ReadDiff(selection.Staged, selection.Unstaged))
            .SwitchTo()
            .ObserveOn(RxSchedulers.MainThreadScheduler)
            .Subscribe(diff =>
            {
                Diff = diff;
                SelectedHunk = diff.HunkCount > 0 ? 0 : -1;
            });

        // The hunk commands act on the hunk under the caret. Lines outside any hunk, such as the file header, keep the
        // current choice.
        _ = this.WhenAnyValue(static x => x.DiffCaretLine)
            .Map(line => line >= 0 && line < Diff.Lines.Count ? Diff.Lines[line].HunkIndex : -1)
            .Keep(static hunk => hunk >= 0)
            .Subscribe(hunk => SelectedHunk = hunk);

        // Ticking Amend with an empty box fills it with the last commit's message, as most git clients do.
        _ = this.WhenAnyValue(static x => x.Amend)
            .Keep(amend => amend && string.IsNullOrWhiteSpace(CommitMessage) && Repository is not null)
            .Map(_ => Repository!.Commits.GetLastMessage().Take(1).Recover(static _ => Signal.Emit(string.Empty)))
            .SwitchTo()
            .ObserveOn(RxSchedulers.MainThreadScheduler)
            .Subscribe(message => CommitMessage = message);
    }

    /// <inheritdoc/>
    public override string Title => "Working copy";

    /// <summary>Gets the files with staged changes.</summary>
    public ObservableCollection<GitFileStatus> Staged { get; } = [];

    /// <summary>Gets the files with unstaged changes, including untracked and conflicted files.</summary>
    public ObservableCollection<GitFileStatus> Unstaged { get; } = [];

    /// <summary>Gets the command that stages the selected unstaged file.</summary>
    public ReactiveCommand<RxVoid, RxVoid> StageCommand { get; }

    /// <summary>Gets the command that stages every change.</summary>
    public ReactiveCommand<RxVoid, RxVoid> StageAllCommand { get; }

    /// <summary>Gets the command that unstages the selected staged file.</summary>
    public ReactiveCommand<RxVoid, RxVoid> UnstageCommand { get; }

    /// <summary>Gets the command that discards the changes to the selected unstaged file.</summary>
    public ReactiveCommand<RxVoid, RxVoid> DiscardCommand { get; }

    /// <summary>Gets the command that stages the selected hunk, or unstages it when a staged file is shown.</summary>
    public ReactiveCommand<RxVoid, RxVoid> StageHunkCommand { get; }

    /// <summary>Gets the command that discards the selected hunk of an unstaged file.</summary>
    public ReactiveCommand<RxVoid, RxVoid> DiscardHunkCommand { get; }

    /// <summary>Gets the command that commits the staged changes, or amends the last commit.</summary>
    public ReactiveCommand<RxVoid, RxVoid> CommitCommand { get; }

    /// <summary>Gets the command that asks to show the history and blame of the selected file. It emits the file path.</summary>
    public ReactiveCommand<RxVoid, string> ShowFileHistoryCommand { get; }

    /// <summary>Gets the command that stops a merge with conflicts.</summary>
    public ReactiveCommand<RxVoid, RxVoid> AbortMergeCommand { get; }

    /// <summary>Gets or sets the selected staged file.</summary>
    [Reactive]
    public partial GitFileStatus? SelectedStaged { get; set; }

    /// <summary>Gets or sets the selected unstaged file.</summary>
    [Reactive]
    public partial GitFileStatus? SelectedUnstaged { get; set; }

    /// <summary>Gets or sets the diff of the selected file.</summary>
    [Reactive]
    public partial UnifiedDiff Diff { get; set; }

    /// <summary>Gets or sets the index of the hunk the hunk commands act on, or -1 for none.</summary>
    [Reactive]
    public partial int SelectedHunk { get; set; }

    /// <summary>Gets or sets the commit message.</summary>
    [Reactive]
    public partial string CommitMessage { get; set; }

    /// <summary>Gets or sets a value indicating whether the commit replaces the last commit.</summary>
    [Reactive]
    public partial bool Amend { get; set; }

    /// <summary>Gets or sets a value indicating whether anything is staged.</summary>
    [Reactive]
    public partial bool HasStagedChanges { get; set; }

    /// <summary>Gets or sets a value indicating whether a merge is waiting for its conflicts to be resolved.</summary>
    [Reactive]
    public partial bool IsMerging { get; set; }

    /// <summary>Gets or sets the zero-based diff line the caret is on. Moving it selects the hunk that holds the line.</summary>
    [Reactive]
    public partial int DiffCaretLine { get; set; }

    /// <summary>Gets or sets the number of times the files have loaded.</summary>
    [Reactive]
    public partial int LoadCount { get; set; }

    /// <summary>Gets a value indicating whether the shown diff is of a staged file.</summary>
    public bool IsShowingStaged => SelectedStaged is not null;

    /// <inheritdoc/>
    protected override async Task<Action> LoadAsync(RepositoryDetails repository, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(repository);

        var files = await repository.WorkingCopy.GetStatus().CollectList().LastAsync(cancellationToken).ConfigureAwait(true);
        var merging = await repository.Merges.IsMergeInProgress().FirstOrDefaultAsync(cancellationToken).ConfigureAwait(true);
        List<GitFileStatus> staged = [];
        List<GitFileStatus> unstaged = [];
        foreach (var file in files)
        {
            if (file.IsStaged)
            {
                staged.Add(file);
            }

            if (file.IsUnstaged || file.IsConflicted)
            {
                unstaged.Add(file);
            }
        }

        return () =>
        {
            var (stagedPath, unstagedPath) = (SelectedStaged?.Path, SelectedUnstaged?.Path);
            Replace(Staged, staged);
            Replace(Unstaged, unstaged);
            HasStagedChanges = staged.Count > 0;
            IsMerging = merging;

            // Keep the same file selected across reloads, so staging one hunk leaves the user where they were.
            SelectedStaged = Find(Staged, stagedPath);
            SelectedUnstaged = SelectedStaged is null ? Find(Unstaged, unstagedPath) : null;
            LoadCount++;
        };
    }

    /// <inheritdoc/>
    protected override void Clear()
    {
        SelectedStaged = null;
        SelectedUnstaged = null;
        Staged.Clear();
        Unstaged.Clear();
        HasStagedChanges = false;
        IsMerging = false;
    }

    /// <summary>Finds a file by path.</summary>
    /// <param name="files">The files.</param>
    /// <param name="path">The path, or <see langword="null"/>.</param>
    /// <returns>The file, or <see langword="null"/>.</returns>
    private static GitFileStatus? Find(ObservableCollection<GitFileStatus> files, string? path)
    {
        if (path is null)
        {
            return null;
        }

        foreach (var file in files)
        {
            if (string.Equals(file.Path, path, StringComparison.Ordinal))
            {
                return file;
            }
        }

        return null;
    }

    /// <summary>Reads the diff of whichever file is selected.</summary>
    /// <param name="staged">The selected staged file.</param>
    /// <param name="unstaged">The selected unstaged file.</param>
    /// <returns>A sequence that emits the parsed diff once.</returns>
    private IObservable<UnifiedDiff> ReadDiff(GitFileStatus? staged, GitFileStatus? unstaged)
    {
        var file = staged ?? unstaged;
        return Repository is not { } repository || file is null
            ? Signal.Emit(UnifiedDiff.Empty)
            : repository.WorkingCopy.GetDiff(file.Path, staged: staged is not null)
            .CollectList()
            .Map(UnifiedDiff.Parse)
            .Recover(error =>
            {
                Output.AppendError(error);
                return Signal.Emit(UnifiedDiff.Empty);
            });
    }

    /// <summary>Stages the selected unstaged file.</summary>
    /// <param name="cancellationToken">Stops the command.</param>
    /// <returns>A task that completes when git has finished.</returns>
    private async Task StageSelectedAsync(CancellationToken cancellationToken) =>
        _ = await Repository!.WorkingCopy.Stage([SelectedUnstaged!.Path]).LastAsync(cancellationToken).ConfigureAwait(true);

    /// <summary>Stages every change.</summary>
    /// <param name="cancellationToken">Stops the command.</param>
    /// <returns>A task that completes when git has finished.</returns>
    private async Task StageAllAsync(CancellationToken cancellationToken) =>
        _ = await Repository!.WorkingCopy.StageAll().LastAsync(cancellationToken).ConfigureAwait(true);

    /// <summary>Unstages the selected staged file.</summary>
    /// <param name="cancellationToken">Stops the command.</param>
    /// <returns>A task that completes when git has finished.</returns>
    private async Task UnstageSelectedAsync(CancellationToken cancellationToken) =>
        _ = await Repository!.WorkingCopy.Unstage([SelectedStaged!.Path]).LastAsync(cancellationToken).ConfigureAwait(true);

    /// <summary>Asks the user to confirm, then discards the changes to the selected unstaged file.</summary>
    /// <param name="cancellationToken">Stops the command.</param>
    /// <returns>A task that completes when git has finished or the user declined.</returns>
    private async Task DiscardSelectedAsync(CancellationToken cancellationToken)
    {
        var (repository, file) = (Repository!, SelectedUnstaged!);
        if (await _dialogs.ConfirmAsync($"Discard every change to {file.Path}? This cannot be undone.").ConfigureAwait(true))
        {
            _ = await repository.WorkingCopy.Discard([file.Path]).LastAsync(cancellationToken).ConfigureAwait(true);
        }
    }

    /// <summary>Stages the selected hunk, or unstages it when the diff shows staged changes.</summary>
    /// <param name="cancellationToken">Stops the command.</param>
    /// <returns>A task that completes when git has finished.</returns>
    private async Task StageHunkAsync(CancellationToken cancellationToken)
    {
        var patch = Diff.BuildHunkPatch(SelectedHunk);
        _ = await Repository!.WorkingCopy.ApplyPatch(patch, PatchTarget.StagingArea, reverse: IsShowingStaged).LastAsync(cancellationToken).ConfigureAwait(true);
    }

    /// <summary>Asks the user to confirm, then removes the selected hunk from the working tree.</summary>
    /// <param name="cancellationToken">Stops the command.</param>
    /// <returns>A task that completes when git has finished or the user declined.</returns>
    private async Task DiscardHunkAsync(CancellationToken cancellationToken)
    {
        if (IsShowingStaged)
        {
            Output.Append("error: unstage the hunk before discarding it.");
            return;
        }

        var patch = Diff.BuildHunkPatch(SelectedHunk);
        if (await _dialogs.ConfirmAsync("Discard this hunk? This cannot be undone.").ConfigureAwait(true))
        {
            _ = await Repository!.WorkingCopy.ApplyPatch(patch, PatchTarget.WorkingTree, reverse: true).LastAsync(cancellationToken).ConfigureAwait(true);
        }
    }

    /// <summary>Commits the staged changes, or amends the last commit, then clears the message.</summary>
    /// <param name="cancellationToken">Stops the command.</param>
    /// <returns>A task that completes when git has finished.</returns>
    private async Task CommitAsync(CancellationToken cancellationToken)
    {
        var commits = Repository!.Commits;
        var commit = Amend ? commits.Amend(CommitMessage) : commits.Create(CommitMessage, author: null, committer: null);
        _ = await commit.LastAsync(cancellationToken).ConfigureAwait(true);
        CommitMessage = string.Empty;
        Amend = false;
    }

    /// <summary>Asks the user to confirm, then stops the merge in progress.</summary>
    /// <param name="cancellationToken">Stops the command.</param>
    /// <returns>A task that completes when git has finished or the user declined.</returns>
    private async Task AbortMergeAsync(CancellationToken cancellationToken)
    {
        if (await _dialogs.ConfirmAsync("Abort the merge and go back to the state before it?").ConfigureAwait(true))
        {
            _ = await Repository!.Merges.AbortMerge().LastAsync(cancellationToken).ConfigureAwait(true);
        }
    }
}
