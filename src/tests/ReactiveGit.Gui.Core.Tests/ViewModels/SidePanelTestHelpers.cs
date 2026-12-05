// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace ReactiveGit.Gui.Core.Tests.ViewModels;

/// <summary>Shared setup for the side panel tests.</summary>
internal static class SidePanelTestHelpers
{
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
}
