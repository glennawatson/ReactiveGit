// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using Avalonia.Controls;

namespace ReactiveGit.Gui.Avalonia.Views;

/// <summary>Asks a yes or no question. The dialog result is <see langword="true"/> for yes.</summary>
[DebuggerDisplay("{Title,nq}")]
public sealed partial class ConfirmWindow : Window
{
    /// <summary>Initializes a new instance of the <see cref="ConfirmWindow"/> class. Used by the XAML previewer.</summary>
    public ConfirmWindow()
        : this(string.Empty)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="ConfirmWindow"/> class.</summary>
    /// <param name="question">The question to ask.</param>
    public ConfirmWindow(string question)
    {
        InitializeComponent();
        Question.Text = question;
        YesButton.Click += (_, _) => Close(true);
        NoButton.Click += (_, _) => Close(false);
    }
}
