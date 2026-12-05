// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Runtime.CompilerServices;
using ReactiveUI.Binding;
using ReactiveUI.Primitives;

namespace ReactiveGit.Gui.Core.ViewModels;

/// <summary>Questions the view models ask the user. The app registers handlers that show dialogs, and tests register their own answers.</summary>
[DebuggerDisplay("Dialogs")]
public sealed class DialogInteractions
{
    /// <summary>Gets the interaction that asks for a folder. The input is the dialog title; the output is the folder, or <see langword="null"/> when cancelled.</summary>
    public Interaction<string, string?> SelectFolder { get; } = new();

    /// <summary>Gets the interaction that asks the user to confirm an action. The input is the question.</summary>
    public Interaction<string, bool> Confirm { get; } = new();

    /// <summary>Gets the interaction that asks for a line of text, such as a branch name. The output is <see langword="null"/> when cancelled.</summary>
    public Interaction<PromptRequest, string?> Prompt { get; } = new();

    /// <summary>Asks the user to confirm an action.</summary>
    /// <param name="question">The question.</param>
    /// <returns><see langword="true"/> when the user agreed.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task<bool> ConfirmAsync(string question) => Confirm.Handle(question).ToTask();

    /// <summary>Asks the user for a line of text.</summary>
    /// <param name="title">The dialog title.</param>
    /// <param name="message">The question.</param>
    /// <param name="initialText">The text the box starts with.</param>
    /// <returns>The trimmed text, or <see langword="null"/> when the user cancelled or left the box empty.</returns>
    public async Task<string?> AskTextAsync(string title, string message, string initialText)
    {
        var answer = await Prompt.Handle(new(title, message, initialText)).ConfigureAwait(true);
        return string.IsNullOrWhiteSpace(answer) ? null : answer.Trim();
    }
}
