// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.ObjectModel;
using System.Diagnostics;
using ReactiveGit.Gui.Core.Models;
using ReactiveUI;
using ReactiveUI.Binding;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Signals;
using ReactiveUI.SourceGenerators;

namespace ReactiveGit.Gui.Core.ViewModels;

/// <summary>A panel that shows part of the selected repository, such as its branches or tags.</summary>
[DebuggerDisplay("{Title,nq}")]
public abstract partial class RepositoryPanelViewModel : ReactiveObject
{
    /// <summary>Counts refreshes so that only the newest one changes the panel.</summary>
    private int _generation;

    /// <summary>Initializes a new instance of the <see cref="RepositoryPanelViewModel"/> class.</summary>
    /// <param name="output">The output panel that receives errors.</param>
    protected RepositoryPanelViewModel(OutputViewModel output)
        : this(output, static repository => repository.RefsChanged)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="RepositoryPanelViewModel"/> class.</summary>
    /// <param name="output">The output panel that receives errors.</param>
    /// <param name="whenStale">Picks the repository signal that means the panel is out of date.</param>
    protected RepositoryPanelViewModel(OutputViewModel output, Func<RepositoryDetails, IObservable<RxVoid>> whenStale)
    {
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(whenStale);

        Output = output;
        RefreshCommand = ReactiveCommand.CreateFromTask(RefreshAsync);
        output.Watch(RefreshCommand.ThrownExceptions);

        // Load when the panel is pointed at a repository, then again each time that repository changes. SwitchTo drops
        // the old repository's signal as soon as another one is selected. Execute runs even while an earlier refresh
        // is still going, unlike InvokeCommand, and RefreshAsync makes sure the newest one wins.
        _ = this.WhenAnyValue(static x => x.Repository)
            .Map(repository => repository is null
                ? Signal.Emit(RxVoid.Default)
                : whenStale(repository).ObserveOn(RxSchedulers.MainThreadScheduler).Prepend(RxVoid.Default))
            .SwitchTo()
            .Subscribe(_ => StartRefresh());
    }

    /// <summary>Gets the panel title.</summary>
    public abstract string Title { get; }

    /// <summary>Gets or sets the repository the panel shows.</summary>
    [Reactive]
    public partial RepositoryDetails? Repository { get; set; }

    /// <summary>Gets the command that reloads the panel from the repository.</summary>
    public ReactiveCommand<RxVoid, RxVoid> RefreshCommand { get; }

    /// <summary>Gets the output panel that receives errors.</summary>
    protected OutputViewModel Output { get; }

    /// <summary>
    /// Reloads the panel from the selected repository, or empties it when none is selected. When refreshes overlap,
    /// only the one started last changes the panel.
    /// </summary>
    /// <param name="cancellationToken">Stops the load.</param>
    /// <returns>A task that completes when the panel is loaded.</returns>
    public async Task RefreshAsync(CancellationToken cancellationToken)
    {
        var generation = Interlocked.Increment(ref _generation);
        var apply = Repository is { } repository ? await LoadAsync(repository, cancellationToken).ConfigureAwait(true) : Clear;
        if (generation == Volatile.Read(ref _generation))
        {
            apply();
        }
    }

    /// <summary>Replaces the items in a collection.</summary>
    /// <typeparam name="T">The item type.</typeparam>
    /// <param name="target">The collection.</param>
    /// <param name="items">The new items.</param>
    protected static void Replace<T>(ObservableCollection<T> target, IList<T> items)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(items);

        target.Clear();
        foreach (var item in items)
        {
            target.Add(item);
        }
    }

    /// <summary>Sends the errors of each command to the output panel for as long as the command lives.</summary>
    /// <param name="commands">The commands.</param>
    protected void Watch(params ReadOnlySpan<IReactiveCommand> commands)
    {
        foreach (var command in commands)
        {
            Output.Watch(command.ThrownExceptions);
        }
    }

    /// <summary>Reads the panel contents from a repository.</summary>
    /// <param name="repository">The repository.</param>
    /// <param name="cancellationToken">Stops the load.</param>
    /// <returns>An action that puts what was read into the panel. It is skipped when a newer refresh has started.</returns>
    protected abstract Task<Action> LoadAsync(RepositoryDetails repository, CancellationToken cancellationToken);

    /// <summary>Empties the panel.</summary>
    protected abstract void Clear();

    /// <summary>Starts a refresh without waiting for it. Errors reach the output panel through the command.</summary>
    private void StartRefresh() => _ = RefreshCommand.Execute().Subscribe(static _ => { }, static _ => { });
}
