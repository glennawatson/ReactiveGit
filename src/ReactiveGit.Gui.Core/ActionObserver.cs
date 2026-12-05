// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;

namespace ReactiveGit.Gui.Core;

/// <summary>An observer that passes each value to an action and ignores the end of the sequence.</summary>
/// <typeparam name="T">The value type.</typeparam>
/// <param name="onNext">Called for each value.</param>
/// <remarks>Used in place of a <c>Subscribe(Action)</c> extension, which is ambiguous between System.Reactive and ReactiveUI.</remarks>
internal sealed class ActionObserver<T>(Action<T> onNext) : IObserver<T>
{
    /// <inheritdoc/>
    public void OnCompleted()
    {
        // The sequences watched here are command and repository streams; their end needs no action.
    }

    /// <inheritdoc/>
    public void OnError(Exception error)
    {
        // Errors reach the user through the commands' ThrownExceptions instead.
    }

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void OnNext(T value) => onNext(value);
}
