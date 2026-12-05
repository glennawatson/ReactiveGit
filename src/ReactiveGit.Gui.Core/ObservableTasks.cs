// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;

namespace ReactiveGit.Gui.Core;

/// <summary>Turns the git library's observable results into tasks the view model commands can await.</summary>
/// <remarks>
/// The library uses System.Reactive and ReactiveUI uses its own operators, so both sets of extension methods are in
/// scope. These helpers subscribe through <see cref="IObservable{T}.Subscribe"/> directly to stay clear of both.
/// </remarks>
internal static class ObservableTasks
{
    /// <summary>Collects every value the sequence produces.</summary>
    /// <typeparam name="T">The value type.</typeparam>
    /// <param name="source">The sequence.</param>
    /// <param name="cancellationToken">Stops waiting and unsubscribes.</param>
    /// <returns>The values, in order.</returns>
    internal static Task<List<T>> ToListAsync<T>(IObservable<T> source, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(source);
        return new TaskObserver<T>(takeFirst: false).RunAsync(source, cancellationToken);
    }

    /// <summary>Waits for the sequence to finish, ignoring its values.</summary>
    /// <typeparam name="T">The value type.</typeparam>
    /// <param name="source">The sequence.</param>
    /// <param name="cancellationToken">Stops waiting and unsubscribes.</param>
    /// <returns>A task that completes when the sequence does.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static Task RunAsync<T>(IObservable<T> source, CancellationToken cancellationToken) => ToListAsync(source, cancellationToken);

    /// <summary>Waits for the first value. Use this for sequences such as the current branch that never finish.</summary>
    /// <typeparam name="T">The value type.</typeparam>
    /// <param name="source">The sequence.</param>
    /// <param name="cancellationToken">Stops waiting and unsubscribes.</param>
    /// <returns>The first value, or the default when the sequence ends without one.</returns>
    internal static async Task<T?> FirstOrDefaultAsync<T>(IObservable<T> source, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(source);
        var values = await new TaskObserver<T>(takeFirst: true).RunAsync(source, cancellationToken).ConfigureAwait(false);
        return values.Count > 0 ? values[0] : default;
    }

    /// <summary>Gathers values into a list and completes a task when the sequence ends, fails, or produces its first value.</summary>
    /// <typeparam name="T">The value type.</typeparam>
    /// <param name="takeFirst">Whether to finish after the first value.</param>
    private sealed class TaskObserver<T>(bool takeFirst) : IObserver<T>
    {
        /// <summary>The values seen so far.</summary>
        private readonly List<T> _values = [];

        /// <summary>Completes when the sequence finishes.</summary>
        private readonly TaskCompletionSource<List<T>> _completion = new(TaskCreationOptions.RunContinuationsAsynchronously);

        /// <summary>Subscribes and waits.</summary>
        /// <param name="source">The sequence.</param>
        /// <param name="cancellationToken">Stops waiting and unsubscribes.</param>
        /// <returns>The values.</returns>
        public async Task<List<T>> RunAsync(IObservable<T> source, CancellationToken cancellationToken)
        {
            using var subscription = source.Subscribe(this);
            await using var registration = cancellationToken.UnsafeRegister(static (state, token) => ((TaskCompletionSource<List<T>>)state!).TrySetCanceled(token), _completion).ConfigureAwait(false);
            return await _completion.Task.ConfigureAwait(false);
        }

        /// <inheritdoc/>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void OnCompleted() => _completion.TrySetResult(_values);

        /// <inheritdoc/>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void OnError(Exception error) => _completion.TrySetException(error);

        /// <inheritdoc/>
        public void OnNext(T value)
        {
            if (_completion.Task.IsCompleted)
            {
                return;
            }

            _values.Add(value);
            if (takeFirst)
            {
                _ = _completion.TrySetResult(_values);
            }
        }
    }
}
