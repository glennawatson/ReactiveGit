// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using ReactiveGit.Gui.Core.Models;
using ReactiveUI.Primitives;

namespace ReactiveGit.Gui.Core.Tests.Models;

/// <summary>Tests for the change signals of <see cref="RepositoryDetails"/>.</summary>
[DebuggerDisplay(nameof(RepositoryDetailsTests))]
public class RepositoryDetailsTests
{
    /// <summary>How long to wait for a change signal.</summary>
    private static readonly TimeSpan SignalTimeout = TimeSpan.FromSeconds(30);

    /// <summary>Verifies that editing a file outside the app signals a working tree change.</summary>
    /// <param name="cancellationToken">Cancels the test.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task WorkingTreeChanged_FileEditedOutsideApp_Emits(CancellationToken cancellationToken)
    {
        await using var repository = await TemporaryGitRepository.CreateAsync(cancellationToken);
        using var details = new RepositoryDetails(repository.Path);
        var changes = 0;
        using var subscription = details.WorkingTreeChanged.Subscribe(_ => Interlocked.Increment(ref changes));

        await File.WriteAllTextAsync(Path.Combine(repository.Path, "edited.txt"), "edited", cancellationToken);

        await Assert.That(() => Volatile.Read(ref changes)).WaitsFor(static count => count.IsGreaterThan(0), SignalTimeout, cancellationToken: cancellationToken);
    }

    /// <summary>Verifies that a commit made outside the app signals a refs change.</summary>
    /// <param name="cancellationToken">Cancels the test.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task RefsChanged_CommitOutsideApp_Emits(CancellationToken cancellationToken)
    {
        await using var repository = await TemporaryGitRepository.CreateAsync(cancellationToken);
        using var details = new RepositoryDetails(repository.Path);
        var changes = 0;
        using var subscription = details.RefsChanged.Subscribe(_ => Interlocked.Increment(ref changes));

        // The test helper runs git through its own process manager, so the app's manager never sees this commit.
        _ = await repository.CommitFileAsync("file.txt", "outside", cancellationToken);

        await Assert.That(() => Volatile.Read(ref changes)).WaitsFor(static count => count.IsGreaterThan(0), SignalTimeout, cancellationToken: cancellationToken);
    }

    /// <summary>Verifies that a command run through the app signals both changes.</summary>
    /// <param name="cancellationToken">Cancels the test.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Changed_CommandFromApp_EmitsWithoutWatcher(CancellationToken cancellationToken)
    {
        await using var repository = await TemporaryGitRepository.CreateAsync(cancellationToken);
        _ = await repository.CommitFileAsync("file.txt", "first", cancellationToken);
        using var details = new RepositoryDetails(repository.Path, watchFiles: false);
        var (refs, tree) = (0, 0);
        using var refsSubscription = details.RefsChanged.Subscribe(_ => Interlocked.Increment(ref refs));
        using var treeSubscription = details.WorkingTreeChanged.Subscribe(_ => Interlocked.Increment(ref tree));

        _ = await details.Tags.CreateTag("v1", target: null, message: null).LastAsync(cancellationToken);

        await Assert.That(() => Volatile.Read(ref refs)).WaitsFor(static count => count.IsGreaterThan(0), SignalTimeout, cancellationToken: cancellationToken);
        await Assert.That(() => Volatile.Read(ref tree)).WaitsFor(static count => count.IsGreaterThan(0), SignalTimeout, cancellationToken: cancellationToken);
    }
}
