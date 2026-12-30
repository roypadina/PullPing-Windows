# For coding agents

PullPing for Windows is the C# and WPF twin of the Mac menu-bar app.
See [CONTRIBUTING.md](CONTRIBUTING.md) for setup and layout.

On Windows 11 x64 with the .NET 10 SDK and the submodules checked out, run:

```powershell
dotnet build PullPing.slnx
tests/Core/bin/Debug/net10.0/PullPing.Core.Tests.exe
tests/AppModel/bin/Debug/net10.0/PullPing.AppModel.Tests.exe
tests/Windows/bin/Debug/net10.0-windows10.0.19041.0/PullPing.Windows.Tests.exe
```

The Agents workflow runs `tests/Agents/agents.ps1` on Windows with PowerShell 7.
It tests commands in four shells and installs the bundled plugin in a temporary
Claude Code profile. It refuses to run outside Windows, outside CI and without its
own made-up home; `-OutsideCi` is for a test PC, never for your own. Never run a
copy or a part of it elsewhere: by name it finds the real app.
`tests/Agents/refusal.ps1` checks the refusal and is safe on every system.

Keep the app generic. Use settings for personal setups and keep personal paths,
account names and project folders out of code, defaults and docs.

This is a public repo. Keep credentials, private data and personal paths out of the
repo, including tests and vectors. Use made-up data.

A change to what the app decides, stores or says is done when both repos have it. The Mac repo is the source of the shared files (`shared.txt`): change them there, never inside the submodule. Order: 1. Mac commit. 2. Here: move the pin (`external/PullPing`), change the C# code, run the tests, push. A fix that starts here: push it, bring it to the Mac repo, then set `twin-seen` there. Every Mac change gets a line in [MAC-CHANGES.md](MAC-CHANGES.md) before the pin passes it: `to do`, `done` or `not for Windows`. The maintainer decides; ask, never answer for them. A change here that the Mac does not need: move `twin-seen` there and say why in the commit.

The `Twin` workflow is red when shared files have moved on or the pin has passed a change without an answer. Its run summary lists
the Mac changes that have no answer, and it opens one issue labelled `twin` when a change has waited for a day. When Windows cannot follow at once,
note the gap in [Differences from the Mac app](README.md#differences-from-the-mac-app).
