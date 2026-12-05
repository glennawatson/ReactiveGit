# ReactiveGit

A desktop Git client for Linux, Windows and macOS. Stage files or single hunks, commit, browse the history graph of every branch, fetch, pull and push, and manage branches, tags, remotes and stashes in one tabbed window.

ReactiveGit is built with [Avalonia](https://avaloniaui.net/), [ReactiveUI](https://www.reactiveui.net/) and [ReactiveUI.Primitives](https://github.com/reactiveui/Primitives). It is also a showcase of how to build an app with them. It uses the Git installed on your computer through [ReactiveGit.Library](https://github.com/glennawatson/ReactiveGit.Library).

![The Changes view: unstaged and staged files, the diff with the selected hunk, and the commit box](docs/images/working-copy.png)

## Get started

Packages are published on [GitHub releases](https://github.com/glennawatson/ReactiveGit/releases). No release has been published yet; until then, run it from source as described in [For developers](#for-developers).

| System | Packages |
|---|---|
| Windows (x64 and ARM64) | MSI installer, MSIX package and portable zip. |
| macOS (Apple silicon and Intel) | Disk image (`.dmg`) and app zip. |
| Linux (x64 and ARM64) | AppImage, `.deb`, `.rpm`, `.tar.gz` and an Arch Linux `PKGBUILD`. |

Git must be installed and on your `PATH`.

1. Choose **File → Open repository** (Ctrl+O) and pick a folder that holds a Git repository. You can also name folders on the command line: `reactivegit ~/source/my-repo`.
2. **Changes** lists what you have changed. Select a file to see its diff, stage it, then write a message and choose **Commit** (Ctrl+Enter).
3. **History** shows the commit graph. Turn on **All branches** to see every branch and tag.
4. The left panel holds the branches, tags, remotes, stashes and reflog of the selected tab.

## Menus

| Menu | Holds |
|---|---|
| **File** | Open, create and close repositories, and exit. |
| **Repository** | Refresh (F5), fetch, pull with merge or rebase, push, push with force-with-lease, new branch, new tag, stash and add remote. |

The toolbar repeats the most used commands: **Fetch**, **Pull**, **Push**, **Branch**, **Stash** and **Refresh**. On the right it shows the current branch and how many commits it has to push and to pull, for example `main: 2 to push, 1 to pull (origin/main)`.

Right-click for the tools that fit what is under the pointer:

| Right-click on | Offers |
|---|---|
| An unstaged file | Stage, discard changes, history and blame |
| A staged file | Unstage, history and blame |
| A commit in History | Check out, new branch or tag here, reset the current branch here (hard, mixed or soft), cherry-pick and revert |
| A changed file under a commit | History and blame |
| A branch | Check out, merge into the current branch, push and set upstream, new, rename and delete |
| A tag or reflog entry | Check out, new branch or tag here, reset here; for a tag, push and delete |

## Features

| Task | Options |
|---|---|
| Stage and commit | Stage or unstage a file, or **Stage all**. Put the caret in a hunk of the diff and choose **Stage / unstage hunk** to stage only that part of a file, or **Discard hunk** to throw it away. Tick **Amend last commit** to replace the last commit; an empty message box fills with the last message. |
| Read diffs | Diffs are coloured by TextMate's diff grammar in light and dark themes. The selected hunk has a band behind it. |
| Browse history | The graph draws each branch in its own lane and colour. Merges show as rings. Labels show HEAD, local and remote branches and tags. Select a commit to read its full message, the files it changed and each file's diff. The list is virtualised, so long histories scroll smoothly. |
| File history and blame | Open **History and blame** on any file. **History** lists the commits that changed the file, following renames, with each diff. **Blame** shows who last changed each line, when, and in which commit. |
| Sync | Fetch every remote, pull with merge or rebase, and push. A branch with no upstream is published to the first remote and starts tracking it. Force-with-lease refuses to overwrite work someone else pushed. |
| Branches | Create from HEAD or from any commit, rename, delete, check out, merge into the current branch and push. Branches with `/` in the name are grouped into folders. |
| Tags | Create lightweight or annotated tags at HEAD or any commit, push and delete them. |
| Remotes | Add, remove and fetch remotes. |
| Stashes | Stash every change, including new files, with a message. Apply, pop or drop a stash. |
| Merges | When a merge stops on conflicts, a banner says so and offers **Abort merge**. |
| Stay current | Views reload when the repository changes, whether the change came from ReactiveGit, another Git tool or an editor. Bursts of changes, such as a build, cause one reload. |
| Output | Shows each Git command that changes the repository, its output and any errors. |

![The History view with the graph of every branch, labels, and the selected commit's files and diff](docs/images/history.png)

![History and blame of one file](docs/images/file-history.png)

## Shortcuts

| Action | Shortcut |
|---|---|
| Open a menu | Alt and the underlined letter, such as Alt+F for File or Alt+R for Repository |
| Open / close a repository | Ctrl+O / Ctrl+W |
| Refresh every view | F5 |
| Commit the staged changes | Ctrl+Enter in the message box |
| Act on the item under the pointer | Right-click |

## Limits

History shows the newest 2000 commits and file history the newest 500. ReactiveGit does not edit history with interactive rebase, resolve conflicts inside the app, or manage submodules and worktrees; use Git for those. Credentials come from your Git credential helper; ReactiveGit never asks for a password itself.

## Report a problem

Report a problem with the [bug form](https://github.com/glennawatson/ReactiveGit/issues/new?template=bugs.yml). Suggest a change with the [feature form](https://github.com/glennawatson/ReactiveGit/issues/new?template=features.yml).

## For developers

See the [contributor guide](CONTRIBUTING.md) to run tests and submit a change. Run the app from source with the .NET 11 SDK:

```sh
cd src
dotnet run --project ReactiveGit.Gui.Avalonia -f net11.0 -- ~/source/my-repo
```

| Folder | Holds |
|---|---|
| `src/ReactiveGit.Gui.Core` | View models and models, with no Avalonia dependency. |
| `src/ReactiveGit.Gui.Avalonia` | The Avalonia views, the commit graph control and the diff viewer. |
| `src/tests` | TUnit tests that run the view models against real temporary repositories. |
| `src/tools` | Single-file tools, such as the Native AOT publish used by the release workflow. |

The app shows these ReactiveUI and Primitives patterns:

| Pattern | Where |
|---|---|
| `WhenAnyValue` → `Map` → `SwitchTo` to load details for the latest selection and drop stale reads | Commit details, file diffs, file history |
| `CombineLatest` to wait for several reads before updating the view | Commit message and changed files |
| `FromEventPattern` → `Keep` → `Throttle` → `Publish().RefCount()` to turn file system events into one shared change signal | `RepositoryDetails` |
| `ReactiveCommand` with `CanExecute` built from `WhenAnyValue`, and `ThrownExceptions` sent to the output panel | Every command |
| A command's results used as a sequence: two views' **History and blame** commands are merged into one subscription | `RepositoryDocumentViewModel` |
| `Interaction` for confirmations and prompts, answered by dialogs in the app and by handlers in tests | `DialogInteractions` |
| `[Reactive]` and `[ReactiveCommand]` from ReactiveUI.SourceGenerators | All view models |
| Awaiting sequences with `CollectList().LastAsync(token)` and `FirstOrDefaultAsync(token)` | Panel loads |

```sh
cd src
dotnet build ReactiveGit.slnx
dotnet test --project tests/ReactiveGit.Gui.Core.Tests/ReactiveGit.Gui.Core.Tests.csproj
```

## License

[MIT](LICENSE).
