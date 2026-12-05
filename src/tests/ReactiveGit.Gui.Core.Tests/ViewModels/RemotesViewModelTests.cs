// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using ReactiveGit.Gui.Core.Models;
using ReactiveGit.Gui.Core.ViewModels;
using ReactiveUI.Primitives;

namespace ReactiveGit.Gui.Core.Tests.ViewModels;

/// <summary>Tests for <see cref="RemotesViewModel"/>.</summary>
[DebuggerDisplay(nameof(RemotesViewModelTests))]
public class RemotesViewModelTests
{
    /// <summary>The output panel shared by the panels under test.</summary>
    private readonly OutputViewModel _output = new();

    /// <summary>The dialogs, answered by the tests.</summary>
    private readonly DialogInteractions _dialogs = new();

    /// <summary>Verifies that adding a remote asks for a name and a URL and lists the new remote.</summary>
    /// <param name="cancellationToken">Cancels the test.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task AddRemoteCommand_NameAndUrl_ListsRemote(CancellationToken cancellationToken)
    {
        await using var repository = await SidePanelTestHelpers.CreateWithCommitAsync(cancellationToken);
        await using var server = await TemporaryGitRepository.CreateAsync(cancellationToken);
        using var details = new RepositoryDetails(repository.Path, watchFiles: false);

        // The first prompt asks for the name, which starts as origin for a repository with no remotes; the second asks for the URL.
        using var prompt = _dialogs.Prompt.RegisterHandler(context => context.SetOutput(context.Input.InitialText.Length > 0 ? context.Input.InitialText : server.Path));
        var panel = new RemotesViewModel(_output, _dialogs) { Repository = details };

        _ = await panel.AddRemoteCommand.Execute().LastAsync(cancellationToken);

        await Assert.That(() => panel.Remotes.Count).WaitsFor(static count => count.IsEqualTo(1), SidePanelTestHelpers.LoadTimeout, cancellationToken: cancellationToken);
        await Assert.That(panel.Remotes[0].Name).IsEqualTo("origin");
        await Assert.That(panel.Remotes[0].FetchUrl).IsEqualTo(server.Path);
    }

    /// <summary>Verifies that fetching a remote brings in its branches, and a confirmed remove takes it away.</summary>
    /// <param name="cancellationToken">Cancels the test.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task FetchThenRemove_Remote_FetchesAndRemoves(CancellationToken cancellationToken)
    {
        await using var repository = await SidePanelTestHelpers.CreateWithCommitAsync(cancellationToken);
        await using var server = await SidePanelTestHelpers.CreateRemoteAsync(repository, cancellationToken);
        _ = await server.CommitFileAsync("remote.txt", "remote", cancellationToken);
        using var details = new RepositoryDetails(repository.Path, watchFiles: false);
        using var confirm = _dialogs.Confirm.RegisterHandler(static context => context.SetOutput(true));
        var panel = new RemotesViewModel(_output, _dialogs) { Repository = details };
        await Assert.That(() => panel.Remotes.Count).WaitsFor(static count => count.IsEqualTo(1), SidePanelTestHelpers.LoadTimeout, cancellationToken: cancellationToken);

        panel.SelectedRemote = panel.Remotes[0];
        _ = await panel.FetchRemoteCommand.Execute().LastAsync(cancellationToken);
        var remoteBranches = await repository.GitAsync(["branch", "--remotes", "--format=%(refname:short)"], cancellationToken);
        await Assert.That(remoteBranches).Contains("origin/main");

        _ = await panel.RemoveRemoteCommand.Execute().LastAsync(cancellationToken);
        await Assert.That(await repository.GitAsync(["remote"], cancellationToken)).IsEmpty();
    }
}
