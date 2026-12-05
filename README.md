# ReactiveGit

A desktop Git client for Linux, Windows and macOS. Browse a repository's history, branches, tags and reflog in one tabbed window, and check out or reset to any of them.

ReactiveGit is built with [Avalonia](https://avaloniaui.net/) and [ReactiveUI](https://www.reactiveui.net/). It runs on .NET 10 and .NET 11, and uses the Git installed on your computer through [ReactiveGit.Library](https://github.com/glennawatson/ReactiveGit.Library).

## Get started

ReactiveGit has no release packages yet. Run it from source with the .NET 11 SDK and Git installed.

```sh
cd src
dotnet run --project ReactiveGit.Gui.Avalonia -f net11.0
```

To open repositories straight away, name their folders after `--`:

```sh
dotnet run --project ReactiveGit.Gui.Avalonia -f net11.0 -- ~/source/my-repo
```

1. Choose **File → Open repository** (Ctrl+O) and pick a folder that holds a Git repository.
2. The centre tab shows the history of the checked-out branch. Select a commit to read its full message.
3. The left panel shows the branches, tags and reflog of the selected tab.
4. Choose **File → Create repository** to run `git init` in a new folder and open it.

## What you can do

| Where | Action |
|---|---|
| History, Tags, Reflog | Right-click an item to reset the current branch to it (hard, mixed or soft), or check it out. A reset asks first. |
| Branches | Select a branch and choose **Check out**. Branches with `/` in the name are grouped into folders. The checked-out branch is bold. |
| Output | Shows each Git command that changes the repository, its output, and any errors. Choose **Clear** to empty it. |
| **Repository → Refresh** (F5) | Reloads the history and every panel. |

## Limits

The history shows the newest 1000 commits of the checked-out branch. ReactiveGit does not commit, merge, rebase, fetch or push yet; use Git for those.

## Report a problem

Report a problem with the [bug form](https://github.com/glennawatson/ReactiveGit/issues/new?template=bugs.yml). Suggest a change with the [feature form](https://github.com/glennawatson/ReactiveGit/issues/new?template=features.yml).

## For developers

See the [contributor guide](CONTRIBUTING.md) to run tests and submit a change.

The view models live in `src/ReactiveGit.Gui.Core` and have no Avalonia dependency, so the tests in `src/tests` run them against real temporary repositories. The Avalonia views are in `src/ReactiveGit.Gui.Avalonia`.

```sh
cd src
dotnet build ReactiveGit.slnx
dotnet test --project tests/ReactiveGit.Gui.Core.Tests/ReactiveGit.Gui.Core.Tests.csproj
```

## License

[MIT](LICENSE).
