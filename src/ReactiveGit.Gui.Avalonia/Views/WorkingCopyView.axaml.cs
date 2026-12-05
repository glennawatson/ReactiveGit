// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using Avalonia.Controls;

namespace ReactiveGit.Gui.Avalonia.Views;

/// <summary>The working copy: unstaged and staged files, the diff with hunk staging, and the commit box.</summary>
public sealed partial class WorkingCopyView : UserControl
{
    /// <summary>Initializes a new instance of the <see cref="WorkingCopyView"/> class.</summary>
    public WorkingCopyView() => InitializeComponent();
}
