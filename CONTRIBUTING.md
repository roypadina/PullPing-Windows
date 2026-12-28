# Contributing to PullPing for Windows

Thanks for your interest! Bug reports, feature ideas, docs and code are all welcome.

## Ground rules

- Submit changes to `main` by pull request for the maintainer to review.
- Be respectful. See the [Code of Conduct](CODE_OF_CONDUCT.md).
- Keep changes focused. One logical change per PR, smallest diff that solves it.
- Keep credentials, private repository and organization names, and personal paths
  out of code, fixtures, screenshots and issues. Use made-up names like `octo-org/widgets`.

## Getting started

Use **Windows 11 x64** and the **.NET 10 SDK** for the full build and test suite.
From PowerShell:

```powershell
git clone --recurse-submodules https://github.com/roypadina/PullPing-Windows.git
cd PullPing-Windows
dotnet build PullPing.slnx
tests/Core/bin/Debug/net10.0/PullPing.Core.Tests.exe
tests/AppModel/bin/Debug/net10.0/PullPing.AppModel.Tests.exe
tests/Windows/bin/Debug/net10.0-windows10.0.19041.0/PullPing.Windows.Tests.exe
```

Use PowerShell 7.2 or later to publish the self-contained Windows files with
`./publish.ps1 -Out ../pullping-program`. On Windows, build the installer with
the [build from source commands](README.md#build-from-source).

## Layout

- `src/Core` contains the GitHub client, poller, event logic, reminders and stores.
- `src/AppModel` holds the app logic. `src/App` is the WPF tray app, main window,
  notification panels and Settings. `src/Cli` builds the `pullping` command.
- `tests/Core` covers the engine and command. `tests/AppModel` covers the app logic.
  `tests/Windows` covers Windows integration and WPF.
- `plugin` holds the Windows Claude Code plugin files. `external/PullPing` supplies
  shared test files, the icon and the plugin marketplace file.
- `publish.ps1` publishes the app and bundles the Claude Code plugin and its
  single-file command. `setup.iss` describes PullPing for the shared Inno Setup
  installer in `external/PadinaDesignSystem/windows/Setup`.

## Workflow

1. Fork and branch with `git checkout -b feat/my-thing`.
2. Make your change, run the tests and try it in the packaged Windows app where applicable.
3. Match the surrounding style. See [AGENTS.md](AGENTS.md) for changes that affect both apps.
4. Update the README and the changelog's `[Unreleased]` section for user-visible changes.
5. Open a pull request against `main`. CI must pass and the maintainer must approve.

## Commit messages

Use [Conventional Commits](https://www.conventionalcommits.org), such as
`feat: ...`, `fix: ...` or `docs: ...`.

## Feature requests and bugs

- **Feature requests.** Search the [open requests](https://github.com/roypadina/PullPing-Windows/issues?q=is%3Aissue+is%3Aopen+label%3Aenhancement) and add a reaction if yours is already there. Otherwise, [open a request](https://github.com/roypadina/PullPing-Windows/issues/new?template=feature_request.yml) and say what you're trying to do.
- **Bugs.** Use the [bug report form](https://github.com/roypadina/PullPing-Windows/issues/new?template=bug_report.yml).
- **Ko-fi supporters.** You can add your Ko-fi name to put your request at the front of the queue. Timing and scope still depend on the change.
- **Bigger changes.** Open an issue before the PR so we agree on the shape first. Small, focused PRs can come straight in.
- Replies are best effort.
