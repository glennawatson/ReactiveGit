// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace ReactiveGit.Gui.Core.ViewModels;

/// <summary>A request for a line of text from the user.</summary>
/// <param name="Title">The dialog title.</param>
/// <param name="Message">The question, such as <c>Name of the new branch</c>.</param>
/// <param name="InitialText">The text the box starts with.</param>
[System.Diagnostics.DebuggerDisplay("{Title,nq}")]
public sealed record PromptRequest(string Title, string Message, string InitialText);
