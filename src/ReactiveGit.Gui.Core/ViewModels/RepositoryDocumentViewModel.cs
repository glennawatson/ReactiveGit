// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Windows.Input;
using ReactiveGit.Gui.Core.Models;
using ReactiveUI;
using ReactiveUI.Binding;
using ReactiveUI.Primitives;

namespace ReactiveGit.Gui.Core.ViewModels;

/// <summary>An open repository tab: its commit history, and the link from its git output to the output panel.</summary>
[DebuggerDisplay("{Title,nq}")]
public sealed class RepositoryDocumentViewModel : IDisposable
{
    /// <summary>Copies git output into the output panel.</summary>
    private readonly IDisposable _output;

    /// <summary>Reloads every panel after a history action changes the repository.</summary>
    private readonly IDisposable _refresh;

    /// <summary>Initializes a new instance of the <see cref="RepositoryDocumentViewModel"/> class.</summary>
    /// <param name="details">The repository. The document takes ownership and disposes it.</param>
    /// <param name="output">The output panel.</param>
    /// <param name="dialogs">The dialogs used to confirm a reset.</param>
    /// <param name="refreshAll">The command that reloads every panel.</param>
    public RepositoryDocumentViewModel(RepositoryDetails details, OutputViewModel output, DialogInteractions dialogs, ICommand refreshAll)
    {
        ArgumentNullException.ThrowIfNull(details);
        ArgumentNullException.ThrowIfNull(output);

        Details = details;
        History = new(output, dialogs) { Repository = details };

        // Git reports output on a background thread; the panel text is bound to the UI.
        _output = details.Process.GitOutput.ObserveOn(RxSchedulers.MainThreadScheduler).Subscribe(new ActionObserver<string>(output.Append));
        _refresh = History.RepositoryChanged.InvokeCommand(refreshAll);
    }

    /// <summary>Gets the repository.</summary>
    public RepositoryDetails Details { get; }

    /// <summary>Gets the tab title.</summary>
    public string Title => Details.FriendlyName;

    /// <summary>Gets the commit history.</summary>
    public CommitHistoryViewModel History { get; }

    /// <inheritdoc/>
    public void Dispose()
    {
        _refresh.Dispose();
        _output.Dispose();
        Details.Dispose();
    }
}
