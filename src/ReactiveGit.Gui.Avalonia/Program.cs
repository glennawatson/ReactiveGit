// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using Avalonia;
using ReactiveUI.Avalonia;

namespace ReactiveGit.Gui.Avalonia;

/// <summary>Starts the app. Each command-line argument is a repository folder to open.</summary>
internal static class Program
{
    /// <summary>Runs the app until the main window closes.</summary>
    /// <param name="args">Repository folders to open.</param>
    /// <returns>The exit code.</returns>
    [STAThread]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static int Main(string[] args) => BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);

    /// <summary>Configures Avalonia. The XAML previewer also calls this.</summary>
    /// <returns>The app builder.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .WithInterFont()
            .LogToTrace()
            .UseReactiveUI(static _ => { });
}
