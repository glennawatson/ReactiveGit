// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Runtime.CompilerServices;
using ReactiveGit.Gui.Core.Models;
using ReactiveGit.Library.Core.Model;
using ReactiveUI;
using ReactiveUI.Binding;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Disposables;
using ReactiveUI.Primitives.Signals;
using ReactiveUI.SourceGenerators;

namespace ReactiveGit.Gui.Core.ViewModels;

/// <summary>
/// An open repository tab: the working copy, the commit history, file inspectors, and fetch, pull and push with the
/// current branch's ahead and behind counts.
/// </summary>
[DebuggerDisplay("{Title,nq}")]
public sealed partial class RepositoryDocumentViewModel : ReactiveObject, IDisposable
{
    /// <summary>The tab index of the working copy view.</summary>
    internal const int WorkingCopyTab = 0;

    /// <summary>The tab index of the history view.</summary>
    internal const int HistoryTab = 1;

    /// <summary>The tab index of the file inspector.</summary>
    internal const int InspectorTab = 2;

    /// <summary>The subscriptions this document owns.</summary>
    private readonly MultipleDisposable _subscriptions = [];

    /// <summary>The output panel.</summary>
    private readonly OutputViewModel _output;

    /// <summary>Initializes a new instance of the <see cref="RepositoryDocumentViewModel"/> class.</summary>
    /// <param name="details">The repository. The document takes ownership and disposes it.</param>
    /// <param name="output">The output panel.</param>
    /// <param name="dialogs">The dialogs used to confirm actions and ask for names.</param>
    public RepositoryDocumentViewModel(RepositoryDetails details, OutputViewModel output, DialogInteractions dialogs)
    {
        ArgumentNullException.ThrowIfNull(details);
        ArgumentNullException.ThrowIfNull(output);

        Details = details;
        _output = output;
        WorkingCopy = new(output, dialogs) { Repository = details };
        History = new(output, dialogs) { Repository = details };
        SyncStatus = string.Empty;

        FetchCommand = ReactiveCommand.CreateFromTask(FetchAsync);
        PullCommand = ReactiveCommand.CreateFromTask<bool>(PullAsync);
        PushCommand = ReactiveCommand.CreateFromTask<bool>(PushAsync, this.WhenAnyValue(static x => x.Branch, static (GitBranch? branch) => branch is not null));
        CloseInspectorCommand = ReactiveCommand.Create(CloseInspector, this.WhenAnyValue(static x => x.Inspector, static (FileInspectorViewModel? inspector) => inspector is not null));
        foreach (var errors in new[] { FetchCommand.ThrownExceptions, PullCommand.ThrownExceptions, PushCommand.ThrownExceptions })
        {
            output.Watch(errors);
        }

        // A sync command is busy while any one of them runs, so the toolbar can show progress and the others wait.
        _subscriptions.Add(
            FetchCommand.IsExecuting.CombineLatest(PullCommand.IsExecuting, PushCommand.IsExecuting, static (fetch, pull, push) => fetch || pull || push)
                .Subscribe(busy => IsSyncing = busy));

        // Either view can ask for a file's history; a command's results are a sequence like any other.
        _subscriptions.Add(WorkingCopy.ShowFileHistoryCommand.Merge(History.ShowFileHistoryCommand).Subscribe(InspectFile));

        // Git reports output on a background thread; the panel text is bound to the UI.
        _subscriptions.Add(details.Process.GitOutput.ObserveOn(RxSchedulers.MainThreadScheduler).Subscribe(output.Append));

        // Re-read the branch and its ahead and behind counts whenever the refs move, from the app or outside it.
        _subscriptions.Add(
            details.RefsChanged
                .Prepend(RxVoid.Default)
                .Map(_ => ReadTracking(details))
                .SwitchTo()
                .ObserveOn(RxSchedulers.MainThreadScheduler)
                .Subscribe(ShowTracking));
    }

    /// <summary>Gets the repository.</summary>
    public RepositoryDetails Details { get; }

    /// <summary>Gets the tab title.</summary>
    public string Title => Details.FriendlyName;

    /// <summary>Gets the working copy view.</summary>
    public WorkingCopyViewModel WorkingCopy { get; }

    /// <summary>Gets the commit history.</summary>
    public CommitHistoryViewModel History { get; }

    /// <summary>Gets the command that fetches every remote.</summary>
    public ReactiveCommand<RxVoid, RxVoid> FetchCommand { get; }

    /// <summary>Gets the command that pulls the current branch. The parameter says whether to rebase instead of merging.</summary>
    public ReactiveCommand<bool, RxVoid> PullCommand { get; }

    /// <summary>Gets the command that pushes the current branch. The parameter says whether to force with lease.</summary>
    public ReactiveCommand<bool, RxVoid> PushCommand { get; }

    /// <summary>Gets the command that closes the file inspector.</summary>
    public ReactiveCommand<RxVoid, RxVoid> CloseInspectorCommand { get; }

    /// <summary>Gets or sets the checked-out branch.</summary>
    [Reactive]
    public partial GitBranch? Branch { get; set; }

    /// <summary>Gets or sets the upstream and the ahead and behind counts of the checked-out branch.</summary>
    [Reactive]
    public partial GitTrackingStatus? Tracking { get; set; }

    /// <summary>Gets or sets a short description of the branch's sync state, such as <c>main ↑2 ↓1 origin/main</c>.</summary>
    [Reactive]
    public partial string SyncStatus { get; set; }

    /// <summary>Gets or sets a value indicating whether a fetch, pull or push is running.</summary>
    [Reactive]
    public partial bool IsSyncing { get; set; }

    /// <summary>Gets or sets the open file inspector.</summary>
    [Reactive]
    public partial FileInspectorViewModel? Inspector { get; set; }

    /// <summary>Gets or sets the selected tab: <see cref="WorkingCopyTab"/>, <see cref="HistoryTab"/> or <see cref="InspectorTab"/>.</summary>
    [Reactive]
    public partial int SelectedTab { get; set; }

    /// <summary>Reloads every view in the document.</summary>
    /// <param name="cancellationToken">Stops the reload.</param>
    /// <returns>A task that completes when the views are loaded.</returns>
    public async Task RefreshAsync(CancellationToken cancellationToken)
    {
        await WorkingCopy.RefreshAsync(cancellationToken).ConfigureAwait(true);
        await History.RefreshAsync(cancellationToken).ConfigureAwait(true);
        if (Inspector is { } inspector)
        {
            await inspector.RefreshAsync(cancellationToken).ConfigureAwait(true);
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _subscriptions.Dispose();
        WorkingCopy.Repository = null;
        History.Repository = null;
        Inspector = null;
        Details.Dispose();
    }

    /// <summary>Formats the sync state shown in the toolbar.</summary>
    /// <param name="branch">The checked-out branch.</param>
    /// <param name="tracking">The tracking state.</param>
    /// <returns>The text.</returns>
    internal static string FormatSyncStatus(GitBranch? branch, GitTrackingStatus? tracking)
    {
        if (branch is null)
        {
            return "Detached HEAD";
        }

        if (tracking?.Upstream is not { } upstream)
        {
            return $"{branch.FriendlyName}: not published";
        }

        return tracking is { Ahead: 0, Behind: 0 }
            ? $"{branch.FriendlyName}: up to date with {upstream}"
            : $"{branch.FriendlyName}: {tracking.Ahead} to push, {tracking.Behind} to pull ({upstream})";
    }

    /// <summary>Reads the checked-out branch and its tracking state, or nothing when HEAD is detached or git fails.</summary>
    /// <param name="details">The repository.</param>
    /// <returns>A sequence that emits once.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static IObservable<(GitBranch? Branch, GitTrackingStatus? Tracking)> ReadTracking(RepositoryDetails details) =>
        details.Branches.CurrentBranch
            .Take(1)
            .FlatMap(branch => details.Remotes.GetTrackingStatus(branch).Take(1).Map(tracking => ((GitBranch?)branch, (GitTrackingStatus?)tracking)))
            .DefaultIfEmpty((null, null))
            .Recover(static _ => Signal.Emit<(GitBranch? Branch, GitTrackingStatus? Tracking)>((null, null)));

    /// <summary>Finds the remote an upstream branch belongs to.</summary>
    /// <param name="remotes">The remotes.</param>
    /// <param name="upstream">The upstream, such as <c>origin/main</c>.</param>
    /// <returns>The remote name, or <see langword="null"/> when the upstream is a local branch.</returns>
    private static string? FindRemote(IList<GitRemote> remotes, string upstream)
    {
        foreach (var remote in remotes)
        {
            if (upstream.Length > remote.Name.Length && upstream[remote.Name.Length] == '/' && upstream.StartsWith(remote.Name, StringComparison.Ordinal))
            {
                return remote.Name;
            }
        }

        return null;
    }

    /// <summary>Shows the branch and tracking state.</summary>
    /// <param name="state">The branch and tracking state.</param>
    private void ShowTracking((GitBranch? Branch, GitTrackingStatus? Tracking) state)
    {
        Branch = state.Branch;
        Tracking = state.Tracking;
        SyncStatus = FormatSyncStatus(state.Branch, state.Tracking);
    }

    /// <summary>Fetches every remote and prunes branches deleted there.</summary>
    /// <param name="cancellationToken">Stops the fetch.</param>
    /// <returns>A task that completes when the fetch is done.</returns>
    private async Task FetchAsync(CancellationToken cancellationToken) =>
        _ = await Details.Remotes.Fetch(remote: null, prune: true).LastAsync(cancellationToken).ConfigureAwait(true);

    /// <summary>Pulls the current branch from its upstream.</summary>
    /// <param name="rebase"><see langword="true"/> to rebase local commits instead of merging.</param>
    /// <param name="cancellationToken">Stops the pull.</param>
    /// <returns>A task that completes when the pull is done.</returns>
    private async Task PullAsync(bool rebase, CancellationToken cancellationToken) =>
        _ = await Details.Remotes.Pull(rebase).LastAsync(cancellationToken).ConfigureAwait(true);

    /// <summary>Pushes the current branch to its upstream, or publishes it to the first remote when it has none.</summary>
    /// <param name="forceWithLease"><see langword="true"/> to overwrite the remote branch if nobody else has pushed to it.</param>
    /// <param name="cancellationToken">Stops the push.</param>
    /// <returns>A task that completes when the push is done.</returns>
    private async Task PushAsync(bool forceWithLease, CancellationToken cancellationToken)
    {
        var branch = Branch!;
        var remotes = await Details.Remotes.GetRemotes().CollectList().LastAsync(cancellationToken).ConfigureAwait(true);
        if (remotes.Count == 0)
        {
            _output.Append("error: the repository has no remote to push to.");
            return;
        }

        // An upstream such as origin/main names its remote first; a branch with no upstream is published to the first remote.
        var upstreamRemote = Tracking?.Upstream is { } upstream ? FindRemote(remotes, upstream) : null;
        var remote = upstreamRemote ?? remotes[0].Name;
        _ = await Details.Remotes.Push(branch, remote, setUpstream: upstreamRemote is null, forceWithLease).LastAsync(cancellationToken).ConfigureAwait(true);
    }

    /// <summary>Opens the history and blame of a file in the inspector tab.</summary>
    /// <param name="path">The file path, relative to the working tree.</param>
    private void InspectFile(string path)
    {
        Inspector = new(_output, path) { Repository = Details };
        SelectedTab = InspectorTab;
    }

    /// <summary>Closes the inspector and goes back to the history.</summary>
    private void CloseInspector()
    {
        Inspector!.Repository = null;
        Inspector = null;
        SelectedTab = HistoryTab;
    }
}
