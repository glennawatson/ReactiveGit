// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Windows.Input;

namespace ReactiveGit.Gui.Core.ViewModels;

/// <summary>A menu item that acts on the selected commit, tag or reflog entry.</summary>
/// <param name="Title">The menu text.</param>
/// <param name="Command">The command, or <see langword="null"/> for a menu that only holds other items.</param>
/// <param name="Parameter">The value passed to the command.</param>
/// <param name="Children">The items under this one.</param>
[DebuggerDisplay("{Title,nq}")]
public sealed record GitObjectAction(string Title, ICommand? Command, object? Parameter, IReadOnlyList<GitObjectAction> Children);
