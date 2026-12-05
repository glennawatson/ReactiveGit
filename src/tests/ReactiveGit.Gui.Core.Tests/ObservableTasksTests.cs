// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Reactive.Subjects;
using System.Runtime.CompilerServices;

namespace ReactiveGit.Gui.Core.Tests;

/// <summary>Tests for <see cref="ObservableTasks"/>.</summary>
[DebuggerDisplay(nameof(ObservableTasksTests))]
public sealed class ObservableTasksTests : IDisposable
{
    /// <summary>The first value the sequence produces.</summary>
    private const int FirstValue = 1;

    /// <summary>The second value the sequence produces.</summary>
    private const int SecondValue = 2;

    /// <summary>The sequence under test.</summary>
    private readonly Subject<int> _source = new();

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Dispose() => _source.Dispose();

    /// <summary>Verifies that every value is collected once the sequence ends.</summary>
    /// <param name="cancellationToken">Cancels the test.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task ToListAsync_SequenceCompletes_ReturnsAllValues(CancellationToken cancellationToken)
    {
        var task = ObservableTasks.ToListAsync(_source, cancellationToken);
        _source.OnNext(FirstValue);
        _source.OnNext(SecondValue);
        _source.OnCompleted();

        await Assert.That(await task).IsEquivalentTo([FirstValue, SecondValue], TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }

    /// <summary>Verifies that a failing sequence fails the task with the same error.</summary>
    /// <param name="cancellationToken">Cancels the test.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task ToListAsync_SequenceFails_Throws(CancellationToken cancellationToken)
    {
        var task = ObservableTasks.ToListAsync(_source, cancellationToken);
        _source.OnError(new InvalidOperationException("broken"));

        await Assert.That(async () => await task).Throws<InvalidOperationException>().WithMessage("broken");
    }

    /// <summary>Verifies that cancelling stops waiting and unsubscribes.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task ToListAsync_Cancelled_ThrowsAndUnsubscribes()
    {
        using var cancellation = new CancellationTokenSource();
        var task = ObservableTasks.ToListAsync(_source, cancellation.Token);

        await cancellation.CancelAsync();

        await Assert.That(async () => await task).Throws<TaskCanceledException>();
        await Assert.That(_source.HasObservers).IsFalse();
    }

    /// <summary>Verifies that the first value is returned without waiting for the sequence to end.</summary>
    /// <param name="cancellationToken">Cancels the test.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task FirstOrDefaultAsync_NeverEnding_ReturnsFirstValue(CancellationToken cancellationToken)
    {
        var task = ObservableTasks.FirstOrDefaultAsync(_source, cancellationToken);
        _source.OnNext(FirstValue);
        _source.OnNext(SecondValue);

        await Assert.That(await task).IsEqualTo(FirstValue);
        await Assert.That(_source.HasObservers).IsFalse();
    }

    /// <summary>Verifies that an empty sequence gives the default value.</summary>
    /// <param name="cancellationToken">Cancels the test.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task FirstOrDefaultAsync_Empty_ReturnsDefault(CancellationToken cancellationToken)
    {
        var task = ObservableTasks.FirstOrDefaultAsync(_source, cancellationToken);
        _source.OnCompleted();

        await Assert.That(await task).IsEqualTo(default(int));
    }
}
