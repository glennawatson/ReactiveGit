// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace ReactiveGit.Gui.Core.Tests.ViewModels;

/// <summary>Shared setup for the side panel tests.</summary>
internal static class SidePanelTestHelpers
{
    /// <summary>The name given to the remote the tests push to.</summary>
    internal const string RemoteName = "origin";

    /// <summary>How long to wait for a panel to catch up with git.</summary>
    internal static readonly TimeSpan LoadTimeout = TimeSpan.FromSeconds(30);

    /// <summary>Creates a repository with one commit.</summary>
    /// <param name="cancellationToken">Cancels the setup.</param>
    /// <returns>The repository.</returns>
    internal static async Task<TemporaryGitRepository> CreateWithCommitAsync(CancellationToken cancellationToken)
    {
        var repository = await TemporaryGitRepository.CreateAsync(cancellationToken);
        _ = await repository.CommitFileAsync("first.txt", "first", cancellationToken);
        return repository;
    }

    /// <summary>Creates a repository that accepts pushes and adds it to another repository as <see cref="RemoteName"/>.</summary>
    /// <param name="repository">The repository that gets the remote.</param>
    /// <param name="cancellationToken">Cancels the setup.</param>
    /// <returns>The remote repository.</returns>
    internal static async Task<TemporaryGitRepository> CreateRemoteAsync(TemporaryGitRepository repository, CancellationToken cancellationToken)
    {
        var server = await TemporaryGitRepository.CreateAsync(cancellationToken);

        // A pushed branch that is checked out in the server updates its working tree, so the server can also make commits to pull.
        _ = await server.GitAsync(["config", "receive.denyCurrentBranch", "updateInstead"], cancellationToken);
        _ = await repository.GitAsync(["remote", "add", RemoteName, server.Path], cancellationToken);
        return server;
    }
}
