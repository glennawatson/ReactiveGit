// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using ReactiveGit.Gui.Core.ViewModels;

namespace ReactiveGit.Gui.Core.Tests.ViewModels;

/// <summary>Tests for <see cref="MainViewModel"/>.</summary>
[DebuggerDisplay(nameof(MainViewModelTests))]
public class MainViewModelTests
{
    /// <summary>The branch count after adding one branch to a new repository.</summary>
    private const int TwoBranches = 2;

    /// <summary>How long to wait for a panel to load.</summary>
    private static readonly TimeSpan LoadTimeout = TimeSpan.FromSeconds(30);

    /// <summary>The dialogs the view model asks.</summary>
    private readonly DialogInteractions _dialogs = new();

    /// <summary>Verifies that a folder that is not a repository is refused with a message.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task OpenRepository_NotARepository_ReturnsFalse()
    {
        var folder = TemporaryGitRepository.CreateEmptyDirectory();
        try
        {
            using var main = new MainViewModel(_dialogs);

            await Assert.That(main.OpenRepository(folder)).IsFalse();
            await Assert.That(main.Repositories).IsEmpty();
            await Assert.That(main.Output.Text).Contains("is not a git repository");
        }
        finally
        {
            await TemporaryGitRepository.DeleteDirectoryAsync(folder);
        }
    }

    /// <summary>Verifies that opening a repository selects it and loads the side panels.</summary>
    /// <param name="cancellationToken">Cancels the test.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task OpenRepository_Repository_SelectsAndLoadsPanels(CancellationToken cancellationToken)
    {
        await using var repository = await TemporaryGitRepository.CreateAsync(cancellationToken);
        _ = await repository.CommitFileAsync("a.txt", "first", cancellationToken);
        using var main = new MainViewModel(_dialogs);

        await Assert.That(main.OpenRepository(repository.Path)).IsTrue();

        await Assert.That(main.SelectedRepository?.Title).IsEqualTo(Path.GetFileName(repository.Path));
        foreach (var panel in main.Panels)
        {
            await Assert.That(panel.Repository).IsSameReferenceAs(main.SelectedRepository!.Details);
        }

        await Assert.That(() => main.Branches.Roots.Count).WaitsFor(static count => count.IsEqualTo(1), LoadTimeout, cancellationToken: cancellationToken);
        await Assert.That(() => main.SelectedRepository!.History.Commits.Count).WaitsFor(static count => count.IsEqualTo(1), LoadTimeout, cancellationToken: cancellationToken);
    }

    /// <summary>Verifies that opening the same repository twice keeps one tab.</summary>
    /// <param name="cancellationToken">Cancels the test.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task OpenRepository_AlreadyOpen_SelectsExisting(CancellationToken cancellationToken)
    {
        await using var repository = await TemporaryGitRepository.CreateAsync(cancellationToken);
        using var main = new MainViewModel(_dialogs);
        _ = main.OpenRepository(repository.Path);
        var first = main.SelectedRepository;

        _ = main.OpenRepository(repository.Path + Path.DirectorySeparatorChar);

        await Assert.That(main.Repositories).Count().IsEqualTo(1);
        await Assert.That(main.SelectedRepository).IsSameReferenceAs(first);
    }

    /// <summary>Verifies that the open command opens the folder the user picks.</summary>
    /// <param name="cancellationToken">Cancels the test.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task OpenRepositoryCommand_FolderPicked_OpensIt(CancellationToken cancellationToken)
    {
        await using var repository = await TemporaryGitRepository.CreateAsync(cancellationToken);
        _ = _dialogs.SelectFolder.RegisterHandler(context => context.SetOutput(repository.Path));
        using var main = new MainViewModel(_dialogs);

        await ObservableTasks.RunAsync(main.OpenRepositoryCommand.Execute(), cancellationToken);

        await Assert.That(main.Repositories).Count().IsEqualTo(1);
    }

    /// <summary>Verifies that cancelling the folder picker opens nothing.</summary>
    /// <param name="cancellationToken">Cancels the test.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task OpenRepositoryCommand_PickerCancelled_OpensNothing(CancellationToken cancellationToken)
    {
        _ = _dialogs.SelectFolder.RegisterHandler(static context => context.SetOutput(null));
        using var main = new MainViewModel(_dialogs);

        await ObservableTasks.RunAsync(main.OpenRepositoryCommand.Execute(), cancellationToken);

        await Assert.That(main.Repositories).IsEmpty();
    }

    /// <summary>Verifies that the create command runs <c>git init</c> in the picked folder and opens it.</summary>
    /// <param name="cancellationToken">Cancels the test.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task CreateRepositoryCommand_FolderPicked_InitialisesAndOpens(CancellationToken cancellationToken)
    {
        var folder = Path.Combine(TemporaryGitRepository.CreateEmptyDirectory(), "new-repository");
        try
        {
            _ = _dialogs.SelectFolder.RegisterHandler(context => context.SetOutput(folder));
            using var main = new MainViewModel(_dialogs);

            await ObservableTasks.RunAsync(main.CreateRepositoryCommand.Execute(), cancellationToken);

            await Assert.That(Directory.Exists(Path.Combine(folder, ".git"))).IsTrue();
            await Assert.That(main.SelectedRepository?.Title).IsEqualTo("new-repository");
        }
        finally
        {
            await TemporaryGitRepository.DeleteDirectoryAsync(Path.GetDirectoryName(folder)!);
        }
    }

    /// <summary>Verifies that closing the only repository empties the side panels.</summary>
    /// <param name="cancellationToken">Cancels the test.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task CloseRepositoryCommand_OnlyRepository_ClearsSelection(CancellationToken cancellationToken)
    {
        await using var repository = await TemporaryGitRepository.CreateAsync(cancellationToken);
        using var main = new MainViewModel(_dialogs);
        _ = main.OpenRepository(repository.Path);

        await ObservableTasks.RunAsync(main.CloseRepositoryCommand.Execute(), cancellationToken);

        await Assert.That(main.Repositories).IsEmpty();
        await Assert.That(main.SelectedRepository).IsNull();
        foreach (var panel in main.Panels)
        {
            await Assert.That(panel.Repository).IsNull();
        }
    }

    /// <summary>Verifies that a checkout from the branches panel is echoed in the output panel and reloads the history.</summary>
    /// <param name="cancellationToken">Cancels the test.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task BranchCheckout_FromPanel_ShownInOutputAndReloads(CancellationToken cancellationToken)
    {
        await using var repository = await TemporaryGitRepository.CreateAsync(cancellationToken);
        _ = await repository.CommitFileAsync("a.txt", "first", cancellationToken);
        _ = await repository.GitAsync(["branch", "develop"], cancellationToken);
        using var main = new MainViewModel(_dialogs);
        _ = main.OpenRepository(repository.Path);
        await Assert.That(() => main.Branches.Roots.Count).WaitsFor(static count => count.IsEqualTo(TwoBranches), LoadTimeout, cancellationToken: cancellationToken);
        main.Branches.SelectedNode = main.Branches.Roots[0];

        await ObservableTasks.RunAsync(main.Branches.CheckoutCommand.Execute(), cancellationToken);

        await Assert.That(() => main.Output.Text.Contains("checkout develop", StringComparison.Ordinal))
            .WaitsFor(static shown => shown.IsTrue(), LoadTimeout, cancellationToken: cancellationToken);
        await Assert.That(() => main.SelectedRepository!.History.Branch?.FriendlyName).WaitsFor(static name => name.IsEqualTo("develop"), LoadTimeout, cancellationToken: cancellationToken);
    }
}
