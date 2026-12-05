// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using ReactiveGit.Library.Core.Managers;
using ReactiveGit.Library.GitProcess.Managers;

namespace ReactiveGit.Gui.Core.Models;

/// <summary>An open repository and the git managers that work on it.</summary>
[DebuggerDisplay("{Path,nq}")]
public sealed class RepositoryDetails : IDisposable
{
    /// <summary>The process manager, kept so it can be disposed with the repository.</summary>
    private readonly GitProcessManager _process;

    /// <summary>The branch manager, kept so it can be disposed with the repository.</summary>
    private readonly BranchManager _branches;

    /// <summary>Initializes a new instance of the <see cref="RepositoryDetails"/> class.</summary>
    /// <param name="path">The working tree folder of the repository.</param>
    /// <exception cref="DirectoryNotFoundException">The folder does not exist.</exception>
    public RepositoryDetails(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        if (!Directory.Exists(path))
        {
            throw new DirectoryNotFoundException($"The repository folder '{path}' does not exist.");
        }

        Path = path;
        FriendlyName = System.IO.Path.GetFileName(System.IO.Path.TrimEndingDirectorySeparator(path));
        _process = new(path);
        _branches = new(_process);
        GitObjects = new GitObjectManager(_process);
        RefLog = new RefLogManager(_process);
        Tags = new TagManager(_process);
    }

    /// <summary>Gets the working tree folder.</summary>
    public string Path { get; }

    /// <summary>Gets the folder name, shown as the repository title.</summary>
    public string FriendlyName { get; }

    /// <summary>Gets the manager that runs git and reports its output.</summary>
    public IGitRepositoryManager Process => _process;

    /// <summary>Gets the branch manager.</summary>
    public IBranchManager Branches => _branches;

    /// <summary>Gets the manager that resets and checks out commits.</summary>
    public IGitObjectManager GitObjects { get; }

    /// <summary>Gets the reflog manager.</summary>
    public IRefLogManager RefLog { get; }

    /// <summary>Gets the tag manager.</summary>
    public ITagManager Tags { get; }

    /// <inheritdoc/>
    public void Dispose()
    {
        _branches.Dispose();
        _process.Dispose();
    }
}
