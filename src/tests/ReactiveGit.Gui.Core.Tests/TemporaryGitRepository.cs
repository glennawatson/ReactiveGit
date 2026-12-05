// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using ReactiveGit.Library.GitProcess.Managers;
using ReactiveUI.Primitives;

namespace ReactiveGit.Gui.Core.Tests;

/// <summary>A git repository in a new temporary directory, deleted when disposed.</summary>
internal sealed class TemporaryGitRepository : IAsyncDisposable
{
    /// <summary>The git command that sets repository configuration.</summary>
    private const string ConfigCommand = "config";

    /// <summary>The git configuration value that turns a setting off.</summary>
    private const string FalseValue = "false";

    /// <summary>The longest time to keep retrying a directory delete.</summary>
    private static readonly TimeSpan DeleteTimeout = TimeSpan.FromSeconds(30);

    /// <summary>The pause between directory delete attempts.</summary>
    private static readonly TimeSpan DeleteRetryDelay = TimeSpan.FromMilliseconds(200);

    /// <summary>Initializes a new instance of the <see cref="TemporaryGitRepository"/> class.</summary>
    /// <param name="path">The working tree directory.</param>
    private TemporaryGitRepository(string path)
    {
        Path = path;
        Process = new(path);
    }

    /// <summary>Gets the working tree directory.</summary>
    internal string Path { get; }

    /// <summary>Gets the process manager used to set the repository up.</summary>
    internal GitProcessManager Process { get; }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        Process.Dispose();
        await DeleteDirectoryAsync(Path);
    }

    /// <summary>Creates an empty directory under the temporary folder.</summary>
    /// <returns>The directory path.</returns>
    internal static string CreateEmptyDirectory()
    {
        var path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "reactivegit-gui-tests", Guid.NewGuid().ToString("N"));
        _ = Directory.CreateDirectory(path);
        return path;
    }

    /// <summary>Creates a repository on a <c>main</c> branch with a test identity, and signing and background maintenance turned off.</summary>
    /// <param name="cancellationToken">Cancels the setup.</param>
    /// <returns>The repository.</returns>
    internal static async Task<TemporaryGitRepository> CreateAsync(CancellationToken cancellationToken)
    {
        var repository = new TemporaryGitRepository(CreateEmptyDirectory());
        await repository.GitAsync(["init", "--initial-branch=main"], cancellationToken);
        await repository.GitAsync([ConfigCommand, "user.name", "Test User"], cancellationToken);
        await repository.GitAsync([ConfigCommand, "user.email", "test@example.com"], cancellationToken);
        await repository.GitAsync([ConfigCommand, "commit.gpgsign", FalseValue], cancellationToken);
        await repository.GitAsync([ConfigCommand, "tag.gpgsign", FalseValue], cancellationToken);

        // Stop git from starting background maintenance that would keep files open after a test ends.
        await repository.GitAsync([ConfigCommand, "gc.auto", "0"], cancellationToken);
        await repository.GitAsync([ConfigCommand, "maintenance.auto", FalseValue], cancellationToken);
        await repository.GitAsync([ConfigCommand, "core.fsmonitor", FalseValue], cancellationToken);

        // Git for Windows turns on line-ending conversion, which would change the file contents the tests compare.
        await repository.GitAsync([ConfigCommand, "core.autocrlf", FalseValue], cancellationToken);
        return repository;
    }

    /// <summary>
    /// Deletes a directory tree, clearing read-only flags that git sets on object files. On Windows a file can stay
    /// locked for a moment after the process that used it exits, for example while antivirus scans it, so the delete
    /// is retried until it succeeds or a short time limit passes.
    /// </summary>
    /// <param name="path">The directory.</param>
    /// <returns>A task that completes when the directory is gone.</returns>
    internal static async Task DeleteDirectoryAsync(string path)
    {
        using var timeout = new CancellationTokenSource(DeleteTimeout);
        while (true)
        {
            try
            {
                DeleteDirectoryOnce(path);
                return;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException && !timeout.IsCancellationRequested)
            {
                await Task.Delay(DeleteRetryDelay, CancellationToken.None);
            }
        }
    }

    /// <summary>Runs git in the repository.</summary>
    /// <param name="arguments">The git arguments.</param>
    /// <param name="cancellationToken">Cancels the command.</param>
    /// <returns>The standard output lines.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal Task<IList<string>> GitAsync(string[] arguments, CancellationToken cancellationToken) =>
        Process.RunGit(arguments).CollectList().LastAsync(cancellationToken);

    /// <summary>Writes a file, stages it and commits it.</summary>
    /// <param name="fileName">The file name relative to the working tree.</param>
    /// <param name="message">The commit message.</param>
    /// <param name="cancellationToken">Cancels the commands.</param>
    /// <returns>The new commit SHA.</returns>
    internal async Task<string> CommitFileAsync(string fileName, string message, CancellationToken cancellationToken)
    {
        await File.WriteAllTextAsync(System.IO.Path.Combine(Path, fileName), message, cancellationToken);
        await GitAsync(["add", "--", fileName], cancellationToken);
        await GitAsync(["commit", "--message", message], cancellationToken);
        return await HeadAsync(cancellationToken);
    }

    /// <summary>Reads the commit that HEAD points to.</summary>
    /// <param name="cancellationToken">Cancels the command.</param>
    /// <returns>The commit SHA.</returns>
    internal async Task<string> HeadAsync(CancellationToken cancellationToken)
    {
        var head = await GitAsync(["rev-parse", "HEAD"], cancellationToken);
        return head[0];
    }

    /// <summary>Makes one attempt to delete a directory tree.</summary>
    /// <param name="path">The directory.</param>
    private static void DeleteDirectoryOnce(string path)
    {
        if (!Directory.Exists(path))
        {
            return;
        }

        foreach (var file in Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories))
        {
            File.SetAttributes(file, FileAttributes.Normal);
        }

        Directory.Delete(path, recursive: true);
    }
}
