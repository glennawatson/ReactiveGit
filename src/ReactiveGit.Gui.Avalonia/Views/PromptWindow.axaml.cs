// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using Avalonia.Controls;
using ReactiveGit.Gui.Core.ViewModels;

namespace ReactiveGit.Gui.Avalonia.Views;

/// <summary>Asks the user for one line of text, such as a branch name.</summary>
[DebuggerDisplay("{Title,nq}")]
public sealed partial class PromptWindow : Window
{
    /// <summary>Initializes a new instance of the <see cref="PromptWindow"/> class. Used by the XAML previewer.</summary>
    public PromptWindow()
        : this(new(string.Empty, string.Empty, string.Empty))
    {
    }

    /// <summary>Initializes a new instance of the <see cref="PromptWindow"/> class.</summary>
    /// <param name="request">The title, question and starting text.</param>
    public PromptWindow(PromptRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        InitializeComponent();
        Title = request.Title;
        Message.Text = request.Message;
        Answer.Text = request.InitialText;
        OkButton.Click += (_, _) => Close(Answer.Text);
        CancelButton.Click += (_, _) => Close(null);
        Opened += (_, _) =>
        {
            _ = Answer.Focus();
            Answer.SelectAll();
        };
    }
}
