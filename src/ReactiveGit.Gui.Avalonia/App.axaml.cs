// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using ReactiveGit.Gui.Avalonia.Views;
using ReactiveGit.Gui.Core.ViewModels;

namespace ReactiveGit.Gui.Avalonia;

/// <summary>The application. Creates the main window and opens any repositories named on the command line.</summary>
public sealed class App : Application
{
    /// <inheritdoc/>
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    /// <inheritdoc/>
    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var dialogs = new DialogInteractions();
            var viewModel = new MainViewModel(dialogs);
            foreach (var path in desktop.Args ?? [])
            {
                _ = viewModel.OpenRepository(path);
            }

            desktop.MainWindow = new MainWindow(dialogs) { DataContext = viewModel };
            desktop.Exit += (_, _) => viewModel.Dispose();
        }

        base.OnFrameworkInitializationCompleted();
    }
}
