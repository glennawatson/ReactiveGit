// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.ObjectModel;
using System.Diagnostics;
using ReactiveGit.Gui.Core.Models;
using ReactiveGit.Library.Core.Model;
using ReactiveUI;
using ReactiveUI.Binding;
using ReactiveUI.Primitives;

namespace ReactiveGit.Gui.Core.ViewModels;

/// <summary>The tags panel. Lists the repository's tags, newest first, with commands to create, delete and push them.</summary>
[DebuggerDisplay("Tags: {Tags.Count}")]
public sealed class TagsViewModel : GitObjectPanelViewModel
{
    /// <summary>Initializes a new instance of the <see cref="TagsViewModel"/> class.</summary>
    /// <param name="output">The output panel that receives errors.</param>
    /// <param name="dialogs">The dialogs used to confirm actions and ask for names.</param>
    public TagsViewModel(OutputViewModel output, DialogInteractions dialogs)
        : base(output, dialogs)
    {
        var selectedTag = this.WhenAnyValue(static x => x.SelectedObject, static x => x.Repository, static (target, repository) => repository is not null && target is GitTag);
        CreateTagCommand = ReactiveCommand.CreateFromTask(CreateTagAsync, this.WhenAnyValue(static x => x.Repository, static (RepositoryDetails? repository) => repository is not null));
        DeleteTagCommand = ReactiveCommand.CreateFromTask(DeleteSelectedAsync, selectedTag);
        PushTagCommand = ReactiveCommand.CreateFromTask(PushSelectedAsync, selectedTag);
        Watch(CreateTagCommand, DeleteTagCommand, PushTagCommand);
        Actions =
        [
            .. Actions,
            new("Push tag", PushTagCommand, null, []),
            new("Delete tag", DeleteTagCommand, null, []),
        ];
    }

    /// <inheritdoc/>
    public override string Title => "Tags";

    /// <summary>Gets the tags.</summary>
    public ObservableCollection<GitTag> Tags { get; } = [];

    /// <summary>Gets the command that asks for a name and an optional message, then tags HEAD.</summary>
    public ReactiveCommand<RxVoid, RxVoid> CreateTagCommand { get; }

    /// <summary>Gets the command that deletes the selected tag.</summary>
    public ReactiveCommand<RxVoid, RxVoid> DeleteTagCommand { get; }

    /// <summary>Gets the command that pushes the selected tag to the first remote.</summary>
    public ReactiveCommand<RxVoid, RxVoid> PushTagCommand { get; }

    /// <inheritdoc/>
    protected override async Task<Action> LoadAsync(RepositoryDetails repository, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(repository);

        List<GitTag> tags = [.. await repository.Tags.GetTags().CollectList().LastAsync(cancellationToken).ConfigureAwait(true)];
        tags.Sort(static (left, right) => right.DateTime.CompareTo(left.DateTime));
        return () => Replace(Tags, tags);
    }

    /// <inheritdoc/>
    protected override void Clear() => Tags.Clear();

    /// <summary>Asks for a name and a message, then tags HEAD. An empty message makes a lightweight tag.</summary>
    /// <param name="cancellationToken">Stops the command.</param>
    /// <returns>A task that completes when the tag exists or the user cancelled.</returns>
    private async Task CreateTagAsync(CancellationToken cancellationToken)
    {
        var repository = Repository!;
        if (await Dialogs.AskTextAsync("New tag", "Name of the new tag at HEAD", string.Empty).ConfigureAwait(true) is not { } name)
        {
            return;
        }

        var message = await Dialogs.AskTextAsync("New tag", "Message for an annotated tag, or leave empty for a lightweight tag", string.Empty).ConfigureAwait(true);
        _ = await repository.Tags.CreateTag(name, target: null, message).LastAsync(cancellationToken).ConfigureAwait(true);
    }

    /// <summary>Asks the user to confirm, then deletes the selected tag.</summary>
    /// <param name="cancellationToken">Stops the command.</param>
    /// <returns>A task that completes when the tag is deleted or the user declined.</returns>
    private async Task DeleteSelectedAsync(CancellationToken cancellationToken)
    {
        var (repository, tag) = (Repository!, (GitTag)SelectedObject!);
        if (await Dialogs.ConfirmAsync($"Delete the tag {tag.Name}?").ConfigureAwait(true))
        {
            _ = await repository.Tags.DeleteTag(tag).LastAsync(cancellationToken).ConfigureAwait(true);
        }
    }

    /// <summary>Pushes the selected tag to the first remote.</summary>
    /// <param name="cancellationToken">Stops the command.</param>
    /// <returns>A task that completes when the push is done.</returns>
    private async Task PushSelectedAsync(CancellationToken cancellationToken)
    {
        var (repository, tag) = (Repository!, (GitTag)SelectedObject!);
        var remote = await repository.Remotes.GetRemotes().FirstOrDefaultAsync(cancellationToken).ConfigureAwait(true);
        if (remote is null)
        {
            Output.Append("error: the repository has no remote to push to.");
            return;
        }

        _ = await repository.Remotes.PushTag(tag, remote.Name).LastAsync(cancellationToken).ConfigureAwait(true);
    }
}
