// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using ReactiveGit.Gui.Core.Models;
using ReactiveGit.Gui.Core.ViewModels;
using ReactiveUI.Primitives;

namespace ReactiveGit.Gui.Core.Tests.ViewModels;

/// <summary>Tests for <see cref="StashesViewModel"/>.</summary>
[DebuggerDisplay(nameof(StashesViewModelTests))]
public class StashesViewModelTests
{
    /// <summary>The uncommitted change the tests stash.</summary>
    private const string WorkInProgress = "work in progress";

    /// <summary>The output panel shared by the panels under test.</summary>
    private readonly OutputViewModel _output = new();

    /// <summary>The dialogs, answered by the tests.</summary>
    private readonly DialogInteractions _dialogs = new();

    /// <summary>Verifies that saving stashes the changes, lists the stash, and popping brings the changes back.</summary>
    /// <param name="cancellationToken">Cancels the test.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task SaveThenPop_ChangedFile_RoundTripsChanges(CancellationToken cancellationToken)
    {
        await using var repository = await SidePanelTestHelpers.CreateWithCommitAsync(cancellationToken);
        var path = Path.Combine(repository.Path, "first.txt");
        await File.WriteAllTextAsync(path, WorkInProgress, cancellationToken);
        using var details = new RepositoryDetails(repository.Path, watchFiles: false);
        using var prompt = _dialogs.Prompt.RegisterHandler(static context => context.SetOutput("halfway"));
        var panel = new StashesViewModel(_output, _dialogs) { Repository = details };

        _ = await panel.SaveCommand.Execute().LastAsync(cancellationToken);

        await Assert.That(() => panel.Stashes.Count).WaitsFor(static count => count.IsEqualTo(1), SidePanelTestHelpers.LoadTimeout, cancellationToken: cancellationToken);
        await Assert.That(panel.Stashes[0].Message).Contains("halfway");
        await Assert.That(await File.ReadAllTextAsync(path, cancellationToken)).IsEqualTo("first");

        panel.SelectedStash = panel.Stashes[0];
        _ = await panel.PopCommand.Execute().LastAsync(cancellationToken);

        await Assert.That(await File.ReadAllTextAsync(path, cancellationToken)).IsEqualTo(WorkInProgress);
        await Assert.That(() => panel.Stashes.Count).WaitsFor(static count => count.IsEqualTo(0), SidePanelTestHelpers.LoadTimeout, cancellationToken: cancellationToken);
    }

    /// <summary>Verifies that applying keeps the stash and a confirmed drop removes it.</summary>
    /// <param name="cancellationToken">Cancels the test.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task ApplyThenDrop_Stash_AppliesAndRemoves(CancellationToken cancellationToken)
    {
        await using var repository = await SidePanelTestHelpers.CreateWithCommitAsync(cancellationToken);
        var path = Path.Combine(repository.Path, "first.txt");
        await File.WriteAllTextAsync(path, WorkInProgress, cancellationToken);
        _ = await repository.GitAsync(["stash", "push"], cancellationToken);
        using var details = new RepositoryDetails(repository.Path, watchFiles: false);
        using var confirm = _dialogs.Confirm.RegisterHandler(static context => context.SetOutput(true));
        var panel = new StashesViewModel(_output, _dialogs) { Repository = details };
        await Assert.That(() => panel.Stashes.Count).WaitsFor(static count => count.IsEqualTo(1), SidePanelTestHelpers.LoadTimeout, cancellationToken: cancellationToken);

        panel.SelectedStash = panel.Stashes[0];
        _ = await panel.ApplyCommand.Execute().LastAsync(cancellationToken);
        await Assert.That(await File.ReadAllTextAsync(path, cancellationToken)).IsEqualTo(WorkInProgress);

        _ = await panel.DropCommand.Execute().LastAsync(cancellationToken);
        await Assert.That(await repository.GitAsync(["stash", "list"], cancellationToken)).IsEmpty();
    }
}
