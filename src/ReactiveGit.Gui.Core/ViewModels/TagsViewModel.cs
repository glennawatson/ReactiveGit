// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.ObjectModel;
using System.Diagnostics;
using ReactiveGit.Gui.Core.Models;
using ReactiveGit.Library.Core.Model;

namespace ReactiveGit.Gui.Core.ViewModels;

/// <summary>The tags panel. Lists the repository's tags, newest first.</summary>
/// <param name="output">The output panel that receives errors.</param>
/// <param name="dialogs">The dialogs used to confirm a reset.</param>
[DebuggerDisplay("Tags: {Tags.Count}")]
public sealed class TagsViewModel(OutputViewModel output, DialogInteractions dialogs) : GitObjectPanelViewModel(output, dialogs)
{
    /// <inheritdoc/>
    public override string Title => "Tags";

    /// <summary>Gets the tags.</summary>
    public ObservableCollection<GitTag> Tags { get; } = [];

    /// <inheritdoc/>
    protected override async Task<Action> LoadAsync(RepositoryDetails repository, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(repository);
        var tags = await ObservableTasks.ToListAsync(repository.Tags.GetTags(), cancellationToken).ConfigureAwait(true);
        tags.Sort(static (left, right) => right.DateTime.CompareTo(left.DateTime));
        return () => Replace(Tags, tags);
    }

    /// <inheritdoc/>
    protected override void Clear() => Tags.Clear();
}
