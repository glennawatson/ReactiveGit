# Contributing to ReactiveGit

## Where to find things

- [README](https://github.com/glennawatson/ReactiveGit#readme): what the app does, with usage examples.
- [Releases](https://github.com/glennawatson/ReactiveGit/releases): version notes for each release.
- [Discussions](https://github.com/glennawatson/ReactiveGit/discussions): questions, ideas and help with using the app.

## Report a bug or request a feature

For a bug, include the version, your operating system, and the steps you took and the repository you opened that show the problem. Describe what you expected and what happened. For a feature request, describe the task you want to complete and give an example of the result you need. [Open a bug report or feature request](https://github.com/glennawatson/ReactiveGit/issues/new/choose).

If you suspect a security vulnerability, report it privately. [Security policy](SECURITY.md).

## Build and test

Install the .NET 11 SDK and the .NET 10 runtime to build and test both target frameworks. Start in the root of your checkout.

```sh
cd src
dotnet build ReactiveGit.slnx -c Release
dotnet test --project tests/ReactiveGit.Gui.Core.Tests/ReactiveGit.Gui.Core.Tests.csproj -c Release
```

Add automated tests for major new functionality. For a bug fix, add or extend a test that reproduces the reported behaviour and passes with the fix. Keep it alongside tests for the same part of the app. [Tests](src/tests/ReactiveGit.Gui.Core.Tests).

## Submit a pull request

1. Fork the repository and create a branch from `main`.
2. Keep the change focused and follow the repository’s [editor settings](.editorconfig). If the change affects a public API or command line option, update the README.
3. Open a pull request against `main`. Describe what changes for users, link any related issue, and list the checks you ran.
