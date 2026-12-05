// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using ReactiveGit.Gui.Core.ViewModels;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Signals;

namespace ReactiveGit.Gui.Core.Tests.ViewModels;

/// <summary>Tests for <see cref="OutputViewModel"/>.</summary>
[DebuggerDisplay(nameof(OutputViewModelTests))]
public class OutputViewModelTests
{
    /// <summary>The view model under test.</summary>
    private readonly OutputViewModel _output = new();

    /// <summary>Verifies that lines and errors are added in order.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Append_LinesAndError_AddsInOrder()
    {
        _output.Append("first");
        _output.AppendError(new InvalidOperationException("broken"));

        await Assert.That(_output.Text).IsEqualTo($"first{Environment.NewLine}error: broken{Environment.NewLine}");
    }

    /// <summary>Verifies that the oldest text is dropped once the panel is full.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Append_PastLimit_KeepsNewestText()
    {
        _output.Append(new('a', OutputViewModel.MaxLength));
        _output.Append("newest");

        await Assert.That(_output.Text.Length).IsEqualTo(OutputViewModel.MaxLength);
        await Assert.That(_output.Text).EndsWith($"newest{Environment.NewLine}");
    }

    /// <summary>Verifies that the clear command empties the panel.</summary>
    /// <param name="cancellationToken">Cancels the test.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task ClearCommand_AfterOutput_EmptiesText(CancellationToken cancellationToken)
    {
        _output.Append("line");

        _ = await _output.ClearCommand.Execute().LastAsync(cancellationToken);

        await Assert.That(_output.Text).IsEmpty();
    }

    /// <summary>Verifies that a watched error stream writes each error to the panel.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Watch_ErrorReported_AppendsError()
    {
        using Signal<Exception> errors = new();
        _output.Watch(errors);

        errors.OnNext(new InvalidOperationException("failed"));

        await Assert.That(_output.Text).Contains("error: failed");
    }
}
