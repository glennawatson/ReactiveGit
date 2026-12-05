// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using ReactiveGit.Library.Core.Managers;
using ReactiveGit.Library.GitProcess.Managers;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Core;
using ReactiveUI.Primitives.Signals;

namespace ReactiveGit.Gui.Core.Models;

/// <summary>One open repository, the managers that run git against it, and signals that say when it changed.</summary>
[DebuggerDisplay("{Path,nq}")]
public sealed class RepositoryDetails : IDisposable
{
    /// <summary>How long changes must stop before the views reload. One commit or build touches many files at once.</summary>
    private static readonly TimeSpan QuietPeriod = TimeSpan.FromMilliseconds(250);

    /// <summary>The process manager that runs git.</summary>
    private readonly GitProcessManager _process;

    /// <summary>The branch manager, kept so it can be disposed.</summary>
    private readonly BranchManager _branches;

    /// <summary>Watches the working tree and the <c>.git</c> folder for changes made outside the app.</summary>
    private readonly FileSystemWatcher? _watcher;

    /// <summary>Initializes a new instance of the <see cref="RepositoryDetails"/> class that watches the folder for outside changes.</summary>
    /// <param name="path">The working tree directory.</param>
    /// <exception cref="DirectoryNotFoundException">The directory does not exist.</exception>
    public RepositoryDetails(string path)
        : this(path, watchFiles: true)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="RepositoryDetails"/> class.</summary>
    /// <param name="path">The working tree directory.</param>
    /// <param name="watchFiles"><see langword="true"/> to report changes made outside the app, such as an edit or a command line commit.</param>
    /// <exception cref="DirectoryNotFoundException">The directory does not exist.</exception>
    public RepositoryDetails(string path, bool watchFiles)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        if (!Directory.Exists(path))
        {
            throw new DirectoryNotFoundException($"The repository folder '{path}' does not exist.");
        }

        Path = path;
        FriendlyName = System.IO.Path.GetFileName(System.IO.Path.TrimEndingDirectorySeparator(path));
        _process = new(path);
        _branches = new(_process);
        GitObjects = new GitObjectManager(_process);
        RefLog = new RefLogManager(_process);
        Tags = new TagManager(_process);
        WorkingCopy = new WorkingCopyManager(_process);
        Commits = new CommitManager(_process);
        Remotes = new RemoteManager(_process);
        Stashes = new StashManager(_process);
        Merges = new MergeManager(_process);
        History = new HistoryManager(_process, _branches);

        var paths = Signal.None<string>();
        if (watchFiles)
        {
            _watcher = TryCreateWatcher(path);
            paths = _watcher is null ? paths : WatchPaths(_watcher);
        }

        // Both sequences start from the app's own git commands, then add outside changes. Publish().RefCount() lets
        // every panel share one subscription to the watcher, and Throttle turns a burst of events into one reload.
        var shared = paths.Publish().RefCount();
        RefsChanged = Signal.Blend(_process.GitUpdated, shared.Keep(IsReferenceChange).Map(static _ => RxVoid.Default))
            .Throttle(QuietPeriod)
            .Publish()
            .RefCount();
        WorkingTreeChanged = Signal.Blend(_process.GitUpdated, shared.Keep(IsWorkingTreeChange).Map(static _ => RxVoid.Default))
            .Throttle(QuietPeriod)
            .Publish()
            .RefCount();
    }

    /// <summary>Gets the working tree directory.</summary>
    public string Path { get; }

    /// <summary>Gets the folder name, shown as the tab title.</summary>
    public string FriendlyName { get; }

    /// <summary>Gets the process manager, for its output and update notifications.</summary>
    public IGitRepositoryManager Process => _process;

    /// <summary>Gets a sequence that emits when branches, tags, HEAD or commits may have changed.</summary>
    public IObservable<RxVoid> RefsChanged { get; }

    /// <summary>Gets a sequence that emits when the working tree or the staging area may have changed.</summary>
    public IObservable<RxVoid> WorkingTreeChanged { get; }

    /// <summary>Gets the branch manager.</summary>
    public IBranchManager Branches => _branches;

    /// <summary>Gets the manager that resets and checks out commits.</summary>
    public IGitObjectManager GitObjects { get; }

    /// <summary>Gets the reflog manager.</summary>
    public IRefLogManager RefLog { get; }

    /// <summary>Gets the tag manager.</summary>
    public ITagManager Tags { get; }

    /// <summary>Gets the working copy manager.</summary>
    public IWorkingCopyManager WorkingCopy { get; }

    /// <summary>Gets the commit manager.</summary>
    public ICommitManager Commits { get; }

    /// <summary>Gets the remote manager.</summary>
    public IRemoteManager Remotes { get; }

    /// <summary>Gets the stash manager.</summary>
    public IStashManager Stashes { get; }

    /// <summary>Gets the merge manager.</summary>
    public IMergeManager Merges { get; }

    /// <summary>Gets the history manager.</summary>
    public IHistoryManager History { get; }

    /// <inheritdoc/>
    public void Dispose()
    {
        _watcher?.Dispose();
        _branches.Dispose();
        _process.Dispose();
    }

    /// <summary>Starts watching a folder, or returns <see langword="null"/> when the system cannot watch it.</summary>
    /// <param name="path">The folder.</param>
    /// <returns>The watcher, or <see langword="null"/>.</returns>
    private static FileSystemWatcher? TryCreateWatcher(string path)
    {
        var watcher = new FileSystemWatcher(path) { IncludeSubdirectories = true, NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.LastWrite };

        try
        {
            watcher.EnableRaisingEvents = true;
            return watcher;
        }
        catch (IOException)
        {
            // Linux limits inotify watches per user. A very large tree can hit that limit; the app still updates after
            // its own commands and on a manual refresh.
            watcher.Dispose();
            return null;
        }
    }

    /// <summary>Turns the watcher's events into a sequence of changed paths, relative to the working tree.</summary>
    /// <param name="watcher">The watcher.</param>
    /// <returns>A sequence of changed paths with <c>/</c> separators.</returns>
    private static IObservable<string> WatchPaths(FileSystemWatcher watcher)
    {
        var changed = Signal.FromEventPattern<FileSystemEventHandler, FileSystemEventArgs>(h => watcher.Changed += h, h => watcher.Changed -= h);
        var created = Signal.FromEventPattern<FileSystemEventHandler, FileSystemEventArgs>(h => watcher.Created += h, h => watcher.Created -= h);
        var deleted = Signal.FromEventPattern<FileSystemEventHandler, FileSystemEventArgs>(h => watcher.Deleted += h, h => watcher.Deleted -= h);
        var renamed = Signal.FromEventPattern<RenamedEventHandler, RenamedEventArgs>(h => watcher.Renamed += h, h => watcher.Renamed -= h);
        return Signal.Blend(changed.Map(RelativePath), created.Map(RelativePath), deleted.Map(RelativePath), renamed.Map(static e => RelativePathOf(e.EventArgs)));

        static string RelativePath(EventPattern<FileSystemEventArgs> change) => RelativePathOf(change.EventArgs);

        static string RelativePathOf(FileSystemEventArgs change) => change.Name?.Replace('\\', '/') ?? string.Empty;
    }

    /// <summary>Checks whether a change moves a branch, a tag or HEAD, as a commit, checkout or fetch made outside the app does.</summary>
    /// <param name="path">The changed path.</param>
    /// <returns><see langword="true"/> for HEAD, refs and packed refs.</returns>
    private static bool IsReferenceChange(string path) =>
        path is ".git/HEAD" or ".git/packed-refs" or ".git/FETCH_HEAD" or ".git/MERGE_HEAD"
        || path.StartsWith(".git/refs/", StringComparison.Ordinal);

    /// <summary>Checks whether a change can alter <c>git status</c>: any edit outside <c>.git</c>, or a change to the index.</summary>
    /// <param name="path">The changed path.</param>
    /// <returns><see langword="true"/> for working tree files and the index.</returns>
    private static bool IsWorkingTreeChange(string path) =>
        // Git writes many other files under .git while it runs. Status reads use --no-optional-locks and never write
        // the index, so watching the index cannot start a reload loop.
        path == ".git/index" || IsReferenceChange(path) || !(path == ".git" || path.StartsWith(".git/", StringComparison.Ordinal));
}
