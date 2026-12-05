// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Text;
using ReactiveGit.Gui.Core.Models;
using ReactiveGit.Gui.Core.ViewModels;
using ReactiveUI.Primitives;

namespace ReactiveGit.Gui.Core.Tests.ViewModels;

/// <summary>Tests for <see cref="WorkingCopyViewModel"/>, run against a real repository.</summary>
[DebuggerDisplay(nameof(WorkingCopyViewModelTests))]
public class WorkingCopyViewModelTests
{
    /// <summary>The file the tests change.</summary>
    private const string FileName = "file.txt";

    /// <summary>The contents written to change a file.</summary>
    private const string ChangedContent = "changed\n";

    /// <summary>The replacement first line.</summary>
    private const string FirstChanged = "first changed";

    /// <summary>The replacement last line.</summary>
    private const string LastChanged = "last changed";

    /// <summary>The number of lines in the committed file. Far enough apart that changing the first and last lines gives two hunks.</summary>
    private const int LineCount = 20;

    /// <summary>The number of hunks when the first and last lines change.</summary>
    private const int TwoHunks = 2;

    /// <summary>How long to wait for the view model to catch up with git.</summary>
    private static readonly TimeSpan LoadTimeout = TimeSpan.FromSeconds(30);

    /// <summary>The output panel shared by the view models under test.</summary>
    private readonly OutputViewModel _output = new();

    /// <summary>The dialogs, answered by the tests.</summary>
    private readonly DialogInteractions _dialogs = new();

    /// <summary>Verifies that modified and untracked files are listed as unstaged, and staged files as staged.</summary>
    /// <param name="cancellationToken">Cancels the test.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Load_MixedChanges_SplitsStagedAndUnstaged(CancellationToken cancellationToken)
    {
        await using var repository = await CreateRepositoryAsync(cancellationToken);
        await File.WriteAllTextAsync(Path.Combine(repository.Path, FileName), ChangedContent, cancellationToken);
        await File.WriteAllTextAsync(Path.Combine(repository.Path, "new.txt"), "new\n", cancellationToken);
        await File.WriteAllTextAsync(Path.Combine(repository.Path, "staged.txt"), "staged\n", cancellationToken);
        _ = await repository.GitAsync(["add", "staged.txt"], cancellationToken);
        using var details = new RepositoryDetails(repository.Path, watchFiles: false);

        var view = new WorkingCopyViewModel(_output, _dialogs) { Repository = details };

        await Assert.That(() => view.Unstaged.Count).WaitsFor(static count => count.IsEqualTo(TwoHunks), LoadTimeout, cancellationToken: cancellationToken);
        await Assert.That(view.Staged.Count).IsEqualTo(1);
        await Assert.That(view.HasStagedChanges).IsTrue();
    }

    /// <summary>Verifies that staging the selected file moves it to the staged list.</summary>
    /// <param name="cancellationToken">Cancels the test.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task StageCommand_SelectedFile_MovesItToStaged(CancellationToken cancellationToken)
    {
        await using var repository = await CreateRepositoryAsync(cancellationToken);
        await File.WriteAllTextAsync(Path.Combine(repository.Path, FileName), ChangedContent, cancellationToken);
        using var details = new RepositoryDetails(repository.Path, watchFiles: false);
        var view = new WorkingCopyViewModel(_output, _dialogs) { Repository = details };
        await Assert.That(() => view.Unstaged.Count).WaitsFor(static count => count.IsEqualTo(1), LoadTimeout, cancellationToken: cancellationToken);

        view.SelectedUnstaged = view.Unstaged[0];
        _ = await view.StageCommand.Execute().LastAsync(cancellationToken);

        await Assert.That(() => view.Staged.Count).WaitsFor(static count => count.IsEqualTo(1), LoadTimeout, cancellationToken: cancellationToken);
        await Assert.That(view.Unstaged).IsEmpty();
    }

    /// <summary>Verifies that staging one hunk stages only that part of the file.</summary>
    /// <param name="cancellationToken">Cancels the test.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task StageHunkCommand_FirstOfTwoHunks_StagesOnlyThatHunk(CancellationToken cancellationToken)
    {
        await using var repository = await CreateRepositoryAsync(cancellationToken);
        await File.WriteAllTextAsync(Path.Combine(repository.Path, FileName), Lines(FirstChanged, LastChanged), cancellationToken);
        using var details = new RepositoryDetails(repository.Path, watchFiles: false);
        var view = new WorkingCopyViewModel(_output, _dialogs) { Repository = details };
        await Assert.That(() => view.Unstaged.Count).WaitsFor(static count => count.IsEqualTo(1), LoadTimeout, cancellationToken: cancellationToken);
        view.SelectedUnstaged = view.Unstaged[0];
        await Assert.That(() => view.Diff.HunkCount).WaitsFor(static count => count.IsEqualTo(TwoHunks), LoadTimeout, cancellationToken: cancellationToken);

        view.SelectedHunk = 0;
        _ = await view.StageHunkCommand.Execute().LastAsync(cancellationToken);

        var staged = string.Join('\n', await repository.GitAsync(["diff", "--cached"], cancellationToken));
        var unstaged = string.Join('\n', await repository.GitAsync(["diff"], cancellationToken));
        await Assert.That(staged).Contains($"+{FirstChanged}");
        await Assert.That(staged).DoesNotContain(LastChanged);
        await Assert.That(unstaged).Contains($"+{LastChanged}");
        await Assert.That(unstaged).DoesNotContain(FirstChanged);
    }

    /// <summary>Verifies that moving the caret into a hunk selects that hunk.</summary>
    /// <param name="cancellationToken">Cancels the test.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task DiffCaretLine_InSecondHunk_SelectsSecondHunk(CancellationToken cancellationToken)
    {
        await using var repository = await CreateRepositoryAsync(cancellationToken);
        await File.WriteAllTextAsync(Path.Combine(repository.Path, FileName), Lines(FirstChanged, LastChanged), cancellationToken);
        using var details = new RepositoryDetails(repository.Path, watchFiles: false);
        var view = new WorkingCopyViewModel(_output, _dialogs) { Repository = details };
        await Assert.That(() => view.Unstaged.Count).WaitsFor(static count => count.IsEqualTo(1), LoadTimeout, cancellationToken: cancellationToken);
        view.SelectedUnstaged = view.Unstaged[0];
        await Assert.That(() => view.Diff.HunkCount).WaitsFor(static count => count.IsEqualTo(TwoHunks), LoadTimeout, cancellationToken: cancellationToken);

        view.DiffCaretLine = view.Diff.Lines.Count - 1;

        await Assert.That(view.SelectedHunk).IsEqualTo(1);
    }

    /// <summary>Verifies that committing with a message creates a commit and clears the box.</summary>
    /// <param name="cancellationToken">Cancels the test.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task CommitCommand_StagedChangeAndMessage_CreatesCommit(CancellationToken cancellationToken)
    {
        await using var repository = await CreateRepositoryAsync(cancellationToken);
        await File.WriteAllTextAsync(Path.Combine(repository.Path, FileName), ChangedContent, cancellationToken);
        _ = await repository.GitAsync(["add", FileName], cancellationToken);
        using var details = new RepositoryDetails(repository.Path, watchFiles: false);
        var view = new WorkingCopyViewModel(_output, _dialogs) { Repository = details };
        await Assert.That(() => view.HasStagedChanges).WaitsFor(static staged => staged.IsTrue(), LoadTimeout, cancellationToken: cancellationToken);

        view.CommitMessage = "Change the file";
        _ = await view.CommitCommand.Execute().LastAsync(cancellationToken);

        var subject = await repository.GitAsync(["log", "-1", "--format=%s"], cancellationToken);
        await Assert.That(subject[0]).IsEqualTo("Change the file");
        await Assert.That(view.CommitMessage).IsEmpty();
    }

    /// <summary>Verifies that the commit command waits for a message.</summary>
    /// <param name="cancellationToken">Cancels the test.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task CommitCommand_NoMessage_CannotExecute(CancellationToken cancellationToken)
    {
        await using var repository = await CreateRepositoryAsync(cancellationToken);
        await File.WriteAllTextAsync(Path.Combine(repository.Path, FileName), ChangedContent, cancellationToken);
        _ = await repository.GitAsync(["add", FileName], cancellationToken);
        using var details = new RepositoryDetails(repository.Path, watchFiles: false);
        var view = new WorkingCopyViewModel(_output, _dialogs) { Repository = details };
        await Assert.That(() => view.HasStagedChanges).WaitsFor(static staged => staged.IsTrue(), LoadTimeout, cancellationToken: cancellationToken);

        var canCommit = await view.CommitCommand.CanExecute.FirstAsync(cancellationToken);

        await Assert.That(canCommit).IsFalse();
    }

    /// <summary>Verifies that ticking Amend with an empty box fills it with the last commit's message.</summary>
    /// <param name="cancellationToken">Cancels the test.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Amend_EmptyMessage_LoadsLastMessage(CancellationToken cancellationToken)
    {
        await using var repository = await CreateRepositoryAsync(cancellationToken);
        using var details = new RepositoryDetails(repository.Path, watchFiles: false);
        var view = new WorkingCopyViewModel(_output, _dialogs) { Repository = details };

        view.Amend = true;

        await Assert.That(() => view.CommitMessage).WaitsFor(static message => message.IsEqualTo("initial"), LoadTimeout, cancellationToken: cancellationToken);
    }

    /// <summary>Verifies that discarding the selected file restores it once the user confirms.</summary>
    /// <param name="cancellationToken">Cancels the test.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task DiscardCommand_Confirmed_RestoresFile(CancellationToken cancellationToken)
    {
        await using var repository = await CreateRepositoryAsync(cancellationToken);
        var path = Path.Combine(repository.Path, FileName);
        await File.WriteAllTextAsync(path, ChangedContent, cancellationToken);
        using var details = new RepositoryDetails(repository.Path, watchFiles: false);
        using var confirm = _dialogs.Confirm.RegisterHandler(static context => context.SetOutput(true));
        var view = new WorkingCopyViewModel(_output, _dialogs) { Repository = details };
        await Assert.That(() => view.Unstaged.Count).WaitsFor(static count => count.IsEqualTo(1), LoadTimeout, cancellationToken: cancellationToken);

        view.SelectedUnstaged = view.Unstaged[0];
        _ = await view.DiscardCommand.Execute().LastAsync(cancellationToken);

        await Assert.That(await File.ReadAllTextAsync(path, cancellationToken)).IsEqualTo(Lines(null, null));
    }

    /// <summary>Builds the file contents: numbered lines, with the first and last lines optionally replaced.</summary>
    /// <param name="first">The new first line, or <see langword="null"/> to keep it.</param>
    /// <param name="last">The new last line, or <see langword="null"/> to keep it.</param>
    /// <returns>The contents.</returns>
    private static string Lines(string? first, string? last)
    {
        var builder = new StringBuilder();
        for (var i = 1; i <= LineCount; i++)
        {
            var line = i switch
            {
                1 when first is not null => first,
                LineCount when last is not null => last,
                _ => $"line {i}",
            };
            _ = builder.Append(line).Append('\n');
        }

        return builder.ToString();
    }

    /// <summary>Creates a repository whose one commit, <c>initial</c>, holds the numbered file.</summary>
    /// <param name="cancellationToken">Cancels the setup.</param>
    /// <returns>The repository.</returns>
    private static async Task<TemporaryGitRepository> CreateRepositoryAsync(CancellationToken cancellationToken)
    {
        var repository = await TemporaryGitRepository.CreateAsync(cancellationToken);
        await File.WriteAllTextAsync(Path.Combine(repository.Path, FileName), Lines(null, null), cancellationToken);
        _ = await repository.GitAsync(["add", FileName], cancellationToken);
        _ = await repository.GitAsync(["commit", "--message", "initial"], cancellationToken);
        return repository;
    }
}
