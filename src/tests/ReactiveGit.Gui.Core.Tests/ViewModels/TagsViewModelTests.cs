// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using ReactiveGit.Gui.Core.Models;
using ReactiveGit.Gui.Core.ViewModels;
using ReactiveUI.Primitives;

namespace ReactiveGit.Gui.Core.Tests.ViewModels;

/// <summary>Tests for the tag commands of <see cref="TagsViewModel"/>.</summary>
[DebuggerDisplay(nameof(TagsViewModelTests))]
public class TagsViewModelTests
{
    /// <summary>The git command that lists and creates tags.</summary>
    private const string TagCommand = "tag";

    /// <summary>The name of the tag the tests create.</summary>
    private const string TagName = "v1";

    /// <summary>The output panel shared by the panels under test.</summary>
    private readonly OutputViewModel _output = new();

    /// <summary>The dialogs, answered by the tests.</summary>
    private readonly DialogInteractions _dialogs = new();

    /// <summary>Verifies that a name and a message make an annotated tag at HEAD.</summary>
    /// <param name="cancellationToken">Cancels the test.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task CreateTagCommand_NameAndMessage_CreatesAnnotatedTag(CancellationToken cancellationToken)
    {
        await using var repository = await SidePanelTestHelpers.CreateWithCommitAsync(cancellationToken);
        using var details = new RepositoryDetails(repository.Path, watchFiles: false);
        var answers = new Queue<string>([TagName, "release notes"]);
        using var prompt = _dialogs.Prompt.RegisterHandler(context => context.SetOutput(answers.Dequeue()));
        var panel = new TagsViewModel(_output, _dialogs) { Repository = details };

        _ = await panel.CreateTagCommand.Execute().LastAsync(cancellationToken);

        var type = await repository.GitAsync(["cat-file", "-t", TagName], cancellationToken);
        await Assert.That(type[0]).IsEqualTo(TagCommand);
        await Assert.That(() => panel.Tags.Count).WaitsFor(static count => count.IsEqualTo(1), SidePanelTestHelpers.LoadTimeout, cancellationToken: cancellationToken);
    }

    /// <summary>Verifies that a confirmed delete removes the selected tag.</summary>
    /// <param name="cancellationToken">Cancels the test.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task DeleteTagCommand_Confirmed_RemovesTag(CancellationToken cancellationToken)
    {
        await using var repository = await SidePanelTestHelpers.CreateWithCommitAsync(cancellationToken);
        _ = await repository.GitAsync([TagCommand, TagName], cancellationToken);
        using var details = new RepositoryDetails(repository.Path, watchFiles: false);
        using var confirm = _dialogs.Confirm.RegisterHandler(static context => context.SetOutput(true));
        var panel = new TagsViewModel(_output, _dialogs) { Repository = details };
        await Assert.That(() => panel.Tags.Count).WaitsFor(static count => count.IsEqualTo(1), SidePanelTestHelpers.LoadTimeout, cancellationToken: cancellationToken);

        panel.SelectedObject = panel.Tags[0];
        _ = await panel.DeleteTagCommand.Execute().LastAsync(cancellationToken);

        await Assert.That(await repository.GitAsync([TagCommand], cancellationToken)).IsEmpty();
    }

    /// <summary>Verifies that pushing a tag sends it to the first remote.</summary>
    /// <param name="cancellationToken">Cancels the test.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task PushTagCommand_WithRemote_PushesTag(CancellationToken cancellationToken)
    {
        await using var repository = await SidePanelTestHelpers.CreateWithCommitAsync(cancellationToken);
        await using var server = await SidePanelTestHelpers.CreateRemoteAsync(repository, cancellationToken);
        _ = await repository.GitAsync([TagCommand, TagName], cancellationToken);
        using var details = new RepositoryDetails(repository.Path, watchFiles: false);
        var panel = new TagsViewModel(_output, _dialogs) { Repository = details };
        await Assert.That(() => panel.Tags.Count).WaitsFor(static count => count.IsEqualTo(1), SidePanelTestHelpers.LoadTimeout, cancellationToken: cancellationToken);

        panel.SelectedObject = panel.Tags[0];
        _ = await panel.PushTagCommand.Execute().LastAsync(cancellationToken);

        await Assert.That(await server.GitAsync([TagCommand], cancellationToken)).Contains(TagName);
    }

    /// <summary>Verifies that pushing a tag with no remote says so in the output.</summary>
    /// <param name="cancellationToken">Cancels the test.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task PushTagCommand_NoRemote_ReportsError(CancellationToken cancellationToken)
    {
        await using var repository = await SidePanelTestHelpers.CreateWithCommitAsync(cancellationToken);
        _ = await repository.GitAsync([TagCommand, TagName], cancellationToken);
        using var details = new RepositoryDetails(repository.Path, watchFiles: false);
        var panel = new TagsViewModel(_output, _dialogs) { Repository = details };
        await Assert.That(() => panel.Tags.Count).WaitsFor(static count => count.IsEqualTo(1), SidePanelTestHelpers.LoadTimeout, cancellationToken: cancellationToken);

        panel.SelectedObject = panel.Tags[0];
        _ = await panel.PushTagCommand.Execute().LastAsync(cancellationToken);

        await Assert.That(_output.Text).Contains("no remote");
    }
}
