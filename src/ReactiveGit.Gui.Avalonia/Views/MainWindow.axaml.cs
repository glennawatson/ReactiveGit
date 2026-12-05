// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using Avalonia.Controls;
using Avalonia.Platform.Storage;
using ReactiveGit.Gui.Core.ViewModels;
using ReactiveUI.Binding;

namespace ReactiveGit.Gui.Avalonia.Views;

/// <summary>The main window. Answers the view models' dialog questions with Avalonia dialogs.</summary>
[DebuggerDisplay("{Title,nq}")]
public sealed partial class MainWindow : Window
{
    /// <summary>Initializes a new instance of the <see cref="MainWindow"/> class. Used by the XAML previewer.</summary>
    public MainWindow()
        : this(new())
    {
    }

    /// <summary>Initializes a new instance of the <see cref="MainWindow"/> class.</summary>
    /// <param name="dialogs">The dialogs this window answers for the life of the app.</param>
    public MainWindow(DialogInteractions dialogs)
    {
        ArgumentNullException.ThrowIfNull(dialogs);

        InitializeComponent();
        _ = dialogs.SelectFolder.RegisterHandler(SelectFolderAsync);
        _ = dialogs.Confirm.RegisterHandler(ConfirmAsync);
        _ = dialogs.Prompt.RegisterHandler(PromptAsync);
        ExitMenuItem.Click += (_, _) => Close();

        // Keep the newest output in view.
        OutputText.PropertyChanged += (_, e) =>
        {
            if (e.Property == TextBox.TextProperty)
            {
                OutputText.CaretIndex = OutputText.Text?.Length ?? 0;
            }
        };
    }

    /// <summary>Shows the folder picker.</summary>
    /// <param name="context">The picker title, and where to put the chosen folder.</param>
    /// <returns>A task that completes when the picker closes.</returns>
    private async Task SelectFolderAsync(IInteractionContext<string, string?> context)
    {
        var folders = await StorageProvider.OpenFolderPickerAsync(new() { Title = context.Input, AllowMultiple = false }).ConfigureAwait(true);
        context.SetOutput(folders.Count > 0 ? folders[0].TryGetLocalPath() : null);
    }

    /// <summary>Shows a yes or no question.</summary>
    /// <param name="context">The question, and where to put the answer.</param>
    /// <returns>A task that completes when the dialog closes.</returns>
    private async Task ConfirmAsync(IInteractionContext<string, bool> context) =>
        context.SetOutput(await new ConfirmWindow(context.Input).ShowDialog<bool>(this).ConfigureAwait(true));

    /// <summary>Shows a prompt for a line of text and returns the answer.</summary>
    /// <param name="context">The interaction context.</param>
    /// <returns>A task that completes when the dialog closes.</returns>
    private async Task PromptAsync(IInteractionContext<PromptRequest, string?> context) =>
        context.SetOutput(await new PromptWindow(context.Input).ShowDialog<string?>(this).ConfigureAwait(true));
}
