// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.ObjectModel;
using System.Diagnostics;
using ReactiveGit.Gui.Core.Models;
using ReactiveGit.Library.Core.Model;
using ReactiveUI.Primitives;

namespace ReactiveGit.Gui.Core.ViewModels;

/// <summary>The reflog panel. Lists where the current branch has pointed, most recent first.</summary>
/// <param name="output">The output panel that receives errors.</param>
/// <param name="dialogs">The dialogs used to confirm a reset.</param>
[DebuggerDisplay("Reflog: {Entries.Count}")]
public sealed class RefLogViewModel(OutputViewModel output, DialogInteractions dialogs) : GitObjectPanelViewModel(output, dialogs)
{
    /// <inheritdoc/>
    public override string Title => "Reflog";

    /// <summary>Gets the reflog entries.</summary>
    public ObservableCollection<GitRefLog> Entries { get; } = [];

    /// <inheritdoc/>
    protected override async Task<Action> LoadAsync(RepositoryDetails repository, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(repository);
        var branch = await repository.Branches.CurrentBranch.FirstOrDefaultAsync(cancellationToken).ConfigureAwait(true);
        var entries = branch is null ? [] : await repository.RefLog.GetRefLog(branch).CollectList().LastAsync(cancellationToken).ConfigureAwait(true);
        return () => Replace(Entries, entries);
    }

    /// <inheritdoc/>
    protected override void Clear() => Entries.Clear();
}
