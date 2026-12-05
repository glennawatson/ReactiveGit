// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using ReactiveGit.Gui.Core.Models;
using ReactiveGit.Gui.Core.Models.Diffs;
using ReactiveGit.Library.Core.Model;
using ReactiveUI;
using ReactiveUI.Binding;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Signals;
using ReactiveUI.SourceGenerators;

namespace ReactiveGit.Gui.Core.ViewModels;

/// <summary>The history and blame of one file: the commits that changed it, each commit's diff of it, and who last changed each line.</summary>
[DebuggerDisplay("{Path,nq}")]
public sealed partial class FileInspectorViewModel : RepositoryPanelViewModel
{
    /// <summary>The most commits listed for one file.</summary>
    internal const int HistoryLimit = 500;

    /// <summary>Initializes a new instance of the <see cref="FileInspectorViewModel"/> class.</summary>
    /// <param name="output">The output panel that receives errors.</param>
    /// <param name="path">The file path, relative to the working tree.</param>
    public FileInspectorViewModel(OutputViewModel output, string path)
        : base(output)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        Path = path;
        SelectedDiff = UnifiedDiff.Empty;

        // The diff follows the selected commit; SwitchTo drops the read for a commit the user has already left.
        _ = this.WhenAnyValue(static x => x.SelectedCommit)
            .Map(commit => commit is null || Repository is not { } repository ? Signal.Emit(UnifiedDiff.Empty) : ReadDiff(repository, commit))
            .SwitchTo()
            .ObserveOn(RxSchedulers.MainThreadScheduler)
            .Subscribe(diff => SelectedDiff = diff);
    }

    /// <inheritdoc/>
    public override string Title => System.IO.Path.GetFileName(Path);

    /// <summary>Gets the file path, relative to the working tree.</summary>
    public string Path { get; }

    /// <summary>Gets the commits that changed the file, newest first, following renames.</summary>
    public ObservableCollection<GitCommit> Commits { get; } = [];

    /// <summary>Gets the blame of the file at HEAD, one entry per line.</summary>
    public ObservableCollection<GitBlameLine> BlameLines { get; } = [];

    /// <summary>Gets or sets the selected commit.</summary>
    [Reactive]
    public partial GitCommit? SelectedCommit { get; set; }

    /// <summary>Gets or sets the diff of the file in the selected commit.</summary>
    [Reactive]
    public partial UnifiedDiff SelectedDiff { get; set; }

    /// <inheritdoc/>
    protected override async Task<Action> LoadAsync(RepositoryDetails repository, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(repository);

        var commits = await repository.History.GetFileHistory(Path, HistoryLimit).CollectList().LastAsync(cancellationToken).ConfigureAwait(true);

        // A file that is new and not yet committed has no blame; show its history and an empty blame.
        var blame = commits.Count == 0
            ? []
            : await repository.History.Blame(Path, revision: null).CollectList().LastAsync(cancellationToken).ConfigureAwait(true);
        return () =>
        {
            Replace(Commits, commits);
            Replace(BlameLines, blame);
            SelectedCommit = Commits.Count > 0 ? Commits[0] : null;
        };
    }

    /// <inheritdoc/>
    protected override void Clear()
    {
        SelectedCommit = null;
        Commits.Clear();
        BlameLines.Clear();
    }

    /// <summary>Reads the file's diff in one commit.</summary>
    /// <param name="repository">The repository.</param>
    /// <param name="commit">The commit.</param>
    /// <returns>A sequence that emits the parsed diff once.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private IObservable<UnifiedDiff> ReadDiff(RepositoryDetails repository, GitCommit commit) =>
        repository.History.GetCommitDiff(commit, Path)
            .CollectList()
            .Map(UnifiedDiff.Parse)
            .Recover(error =>
            {
                Output.AppendError(error);
                return Signal.Emit(UnifiedDiff.Empty);
            });
}
