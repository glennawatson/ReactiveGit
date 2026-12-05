#!/usr/bin/env -S dotnet run --file
#:property TargetFramework=net11.0

// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

// Publishes ReactiveGit as a Native AOT app for one runtime into artifacts/<runtime identifier>, and moves the
// debug symbols to artifacts/symbols/<runtime identifier> so the release packages hold only what runs.
using System.Diagnostics;

const int Usage = 2;

const string ArtifactsFolder = "artifacts";

if (args.Length == 0 || args[0] == "--help")
{
    await Console.Out.WriteLineAsync("dotnet run --file src/tools/Publish.cs -- <runtime identifier> [dotnet publish arguments]");
    return args.Length == 0 ? Usage : 0;
}

var rid = args[0];

if (rid is not ("linux-x64" or "linux-arm64" or "win-x64" or "win-arm64" or "osx-x64" or "osx-arm64"))
{
    await Console.Error.WriteLineAsync($"Unsupported runtime identifier: {rid}");
    return Usage;
}

var root = FindRoot(AppContext.BaseDirectory) ?? FindRoot(Environment.CurrentDirectory)
    ?? throw new InvalidOperationException("Cannot find the repository root (the folder holding src/ReactiveGit.slnx).");

var output = Path.Combine(root, ArtifactsFolder, rid);

var symbols = Path.Combine(root, ArtifactsFolder, "symbols", rid);

if (Directory.Exists(output))
{
    Directory.Delete(output, true);
}

using var cancellation = new CancellationTokenSource();

Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    cancellation.Cancel();
};

string[] arguments =
[
    "publish",
    Path.Combine(root, "src", "ReactiveGit.Gui.Avalonia", "ReactiveGit.Gui.Avalonia.csproj"),
    "-c",
    "Release",
    "-f",
    "net11.0",
    "-r",
    rid,
    "-o",
    output,
    "-p:PublishAot=true",
    .. args[1..],
];

var status = await RunDotnetAsync(root, arguments, cancellation.Token);

if (status != 0)
{
    return status;
}

_ = Directory.CreateDirectory(symbols);

foreach (var file in Directory.EnumerateFiles(output))
{
    if (Path.GetExtension(file) is ".dbg" or ".pdb")
    {
        File.Move(file, Path.Combine(symbols, Path.GetFileName(file)), true);
    }
}

foreach (var directory in Directory.EnumerateDirectories(output, "*.dSYM"))
{
    var target = Path.Combine(symbols, Path.GetFileName(directory));
    if (Directory.Exists(target))
    {
        Directory.Delete(target, true);
    }

    Directory.Move(directory, target);
}

await Console.Out.WriteLineAsync($"Published {rid} to {output}");

return 0;

// Walks up from a folder to the one that holds src/ReactiveGit.slnx.
static string? FindRoot(string start)
{
    for (var directory = new DirectoryInfo(start); directory is not null; directory = directory.Parent)
    {
        if (File.Exists(Path.Combine(directory.FullName, "src", "ReactiveGit.slnx")))
        {
            return directory.FullName;
        }
    }

    return null;
}

// Runs dotnet and returns its exit code, or one when a signal ended it. Cancelling kills the whole process tree.
static async Task<int> RunDotnetAsync(string workingDirectory, string[] arguments, CancellationToken cancellationToken)
{
    var startInfo = new ProcessStartInfo("dotnet") { WorkingDirectory = workingDirectory, UseShellExecute = false };
    foreach (var argument in arguments)
    {
        startInfo.ArgumentList.Add(argument);
    }

    using var process = Process.Start(startInfo) ?? throw new InvalidOperationException("Could not start dotnet.");
    try
    {
        var exit = await process.WaitForExitStatusAsync(cancellationToken);
        return exit is { Signal: null, ExitCode: int code } ? code : 1;
    }
    finally
    {
        if (!process.HasExited)
        {
            process.Kill(true);
        }
    }
}
