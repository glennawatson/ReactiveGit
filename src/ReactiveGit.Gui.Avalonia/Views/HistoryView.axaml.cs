// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using Avalonia.Controls;

namespace ReactiveGit.Gui.Avalonia.Views;

/// <summary>The commit history with its graph, and the message, files and diff of the selected commit.</summary>
public sealed partial class HistoryView : UserControl
{
    /// <summary>Initializes a new instance of the <see cref="HistoryView"/> class.</summary>
    public HistoryView() => InitializeComponent();
}
