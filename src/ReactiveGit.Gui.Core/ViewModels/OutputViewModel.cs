// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Text;
using ReactiveUI;
using ReactiveUI.SourceGenerators;

namespace ReactiveGit.Gui.Core.ViewModels;

/// <summary>The output panel: the git commands the app runs, their output, and any errors.</summary>
[DebuggerDisplay("{Text.Length} characters")]
public sealed partial class OutputViewModel : ReactiveObject
{
    /// <summary>The most text the panel keeps. Older text is dropped first.</summary>
    internal const int MaxLength = 200_000;

    /// <summary>The text shown in the panel.</summary>
    private readonly StringBuilder _buffer = new();

    /// <summary>Initializes a new instance of the <see cref="OutputViewModel"/> class.</summary>
    public OutputViewModel() => Text = string.Empty;

    /// <summary>Gets or sets the text shown in the panel.</summary>
    [Reactive]
    public partial string Text { get; set; }

    /// <summary>Adds a line to the panel.</summary>
    /// <param name="line">The line.</param>
    public void Append(string line)
    {
        _ = _buffer.AppendLine(line);
        if (_buffer.Length > MaxLength)
        {
            _ = _buffer.Remove(0, _buffer.Length - MaxLength);
        }

        Text = _buffer.ToString();
    }

    /// <summary>Adds an error to the panel.</summary>
    /// <param name="exception">The error.</param>
    public void AppendError(Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);
        Append($"error: {exception.Message}");
    }

    /// <summary>Shows every error a command reports. The subscription lasts as long as the command.</summary>
    /// <param name="errors">The command's thrown exceptions.</param>
    public void Watch(IObservable<Exception> errors)
    {
        ArgumentNullException.ThrowIfNull(errors);
        _ = errors.Subscribe(new ActionObserver<Exception>(AppendError));
    }

    /// <summary>Clears the panel.</summary>
    [ReactiveCommand]
    private void Clear()
    {
        _ = _buffer.Clear();
        Text = string.Empty;
    }
}
