// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using ReactiveUI.Binding;

namespace ReactiveGit.Gui.Core.ViewModels;

/// <summary>Questions the view models ask the user. The app registers handlers that show dialogs, and tests register their own answers.</summary>
[DebuggerDisplay("Dialogs")]
public sealed class DialogInteractions
{
    /// <summary>Gets the interaction that asks for a folder. The input is the dialog title; the output is the folder, or <see langword="null"/> when cancelled.</summary>
    public Interaction<string, string?> SelectFolder { get; } = new();

    /// <summary>Gets the interaction that asks the user to confirm an action. The input is the question.</summary>
    public Interaction<string, bool> Confirm { get; } = new();
}
