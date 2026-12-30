# PullPing for Windows

PullPing is a Windows tray app that follows GitHub pull requests, issues and discussions and shows what needs your attention.

[![License](https://img.shields.io/badge/License-MIT-green.svg)](LICENSE)
[![CI](https://github.com/roypadina/PullPing-Windows/actions/workflows/ci.yml/badge.svg)](https://github.com/roypadina/PullPing-Windows/actions/workflows/ci.yml)

## Install

PullPing requires 64-bit Windows 11. The first release is being prepared.
When it is available, get `PullPing-Setup.exe` from the [Releases page](https://github.com/roypadina/PullPing-Windows/releases)
and run it. Setup installs for your Windows account and needs no administrator rights.

The installer is unsigned for now. Windows may show “Windows protected your PC,”
and Smart App Control may block it.

## Updates and uninstall

Release builds check for updates once a day by default and ask before installing.
PullPing waits while an agent is working in the background, a draft is being posted
or you are writing a report.
If the new version fails to start, setup restores the previous version.

To remove PullPing, go to **Windows Settings → Apps → Installed apps → PullPing → Uninstall**.
The uninstaller removes the program, `pullping` from your user PATH, the Start
menu shortcut, the `pullping://` link handler, the start-at-sign-in entry and the
Claude Code plugin installed from this copy. If Claude Code does not answer, the plugin
stays: remove it with `claude plugin uninstall pullping@pullping`. The uninstaller asks
whether to delete the data saved on this PC, including settings, accounts, tokens, rules
and history.

## What it does

- Use the tray panel to see review requests, changes requested on your pull requests,
  failing checks and other activity across your accounts.
- Watch repositories for new items or follow later activity too. Turn on discussion
  tracking in **Settings → Repositories**.
- Get desktop pop-ups and, if you set it up, phone notifications through [ntfy](https://ntfy.sh).
  Mute noisy items or repositories, snooze alerts and set reminders.
- Open the full window for details and activity. PullPing polls GitHub and can also
  refresh on demand.

## GitHub sign-in

In **Settings → Accounts**, add a GitHub.com account. PullPing reads GitHub by default.
For browser sign-in, choose **Sign in with GitHub → Read-Only** and approve the code on
GitHub. Install the PullPing GitHub App on your account or organization and choose
which private repositories it can read. It can read pull requests and their diffs,
issues, discussions and checks. It cannot read the rest of your code or write to GitHub.

You can also use a personal access token. For a fine-grained token, grant read access
to pull requests, issues, commit statuses, checks and Actions, plus discussions if
you track them. CI status can be incomplete with a fine-grained token. For a classic
token, the app lists `public_repo` for public repositories, `repo` for private
repositories and `read:org` for team review requests.

To post drafts from PullPing, use **Read and Write** sign-in or a token with write
access for the review or comment. Read and Write sign-in requests `repo` and
`read:org`. Organizations can require an owner's approval for either sign-in.

## Automations and agents

- In **Settings → Automations**, leave **Run Automations** on and set up rules for
  the events you want. **Ask** offers a Run button. **Run automatically** can start
  Claude Code or Codex when a matching event arrives. A hook can wait for an event
  on one item and runs once by default.
- Turn on **Handle with Agent** to start or resume a session from an item. Linked
  sessions give PullPing a place to deliver new activity. Turn on **Look for earlier
  sessions** if you want it to search local transcripts when there is no link.
- Automatic rules have limits on runs per item, time between runs and failed starts.
  By default, a rule can run 10 times per pull request with 10 minutes between automatic
  runs, and PullPing starts up to three automatic runs per check.
- **Background runs** are off by default. Enable them separately to let Claude Code
  read local clone files and the GitHub material for the run with read-only tools.
  Background runs require Claude Code. The default limits are 20 runs a day and two
  at once. A review or an issue or discussion reply is posted only when you click **Post**.

## Command and Claude Code plugin

PullPing adds `pullping` to your user PATH on its first start. Open a new terminal and run
`pullping --help` for commands to manage rules, hooks, linked sessions and settings.
`pullping setup guide` walks through automation setup.

Use `pullping settings describe` to see the current values and their defaults.
The app applies `app.usageData`, `app.updateChecks` and `app.updateInstall` while
running or at its next start. `settings get` shows the latest queued choice.
These switches read as `null` when the running build lacks the feature.

To connect running Claude Code sessions, install the bundled plugin from
**Settings → Automations** or run `pullping setup install --claude`. Restart open
sessions so they load the plugin. Its hooks and monitor deliver activity to linked
sessions. Use `pullping live status` to check the connection.

## Build from source

On Windows with the .NET 10 SDK and PowerShell 7.2 or later, run:

```powershell
git clone --recurse-submodules https://github.com/roypadina/PullPing-Windows.git
cd PullPing-Windows
./publish.ps1 -Out ../pullping-program
./external/PadinaDesignSystem/windows/Setup/build-setup.ps1 -Script ./setup.iss -Source ../pullping-program -Out ../pullping-setup
```

Run `PullPing-Setup.exe` from the setup output folder. The installed app includes its .NET runtime.
You can run `publish.ps1` on macOS to prepare the program files. Building the installer itself
requires Windows. See [Contributing](CONTRIBUTING.md) for the build and tests.

## Differences from the Mac app

Windows has the PullPing Guide in Settings. Release builds have in-app updates,
bug reports from About without a GitHub account, and a usage data switch in
Settings. What's New starts with the second Windows version.

The Mac launchers are unavailable. On Windows, choose the default terminal,
Windows Terminal or a custom command. **Open Without Showing** opens the default
terminal minimized. Windows Terminal always shows its window, and a custom command
controls how its own window opens.

Windows settings exports omit `app.usageData`, and imports skip it, so usage
consent stays on the PC where the user chose it.

## Privacy

- **Servers.** The app uses `api.github.com` for GitHub data, `github.com` for
  sign-in and `avatars.githubusercontent.com` for account pictures. If you enable
  phone notifications, your ntfy server receives alert text and a short PC name.
  When you start an agent, its provider can receive the prompt and what it reads.
- **On this PC.** Settings, account details, tracked items, activity and logs live
  in `%LOCALAPPDATA%\PullPing`, along with rules, linked sessions, waiting events,
  run files and drafts.
- **Secrets.** GitHub access and refresh tokens, the optional ntfy token and the
  fallback topic URL are stored in `secrets` under that folder. Windows Data
  Protection API (DPAPI) encrypts them for your Windows account. Programs running
  as your Windows user can decrypt them.
- **Feedback.** Reports you send from About in a release build become public
  GitHub issues. You can choose whether to attach app and system details. A report
  you have not sent stays in `report-draft.json` in the data folder until you send
  or clear it.
- **Usage data and updates.** Release builds check GitHub for updates and can
  send a daily usage report with app and Windows versions, update settings,
  which features are on, counts such as launches and pop-ups shown, and which of
  my other apps are installed. The report
  uses a random ID and includes no repository names, titles, account names,
  tokens or ntfy topics. Turn off **Share anonymous usage data** in
  **Welcome** or **Settings → General → Usage Data**. Use **Last report** there
  to see what was sent. Use **Updates** there to change update settings. The build commands
  above leave updates and usage reporting off.

## Source and history

The [Mac repo](https://github.com/roypadina/PullPing) is pinned as the
`external/PullPing` submodule. It supplies shared test files, the icon and the
plugin marketplace file. This history came from the Mac repo's `windows/` folder.
The last Mac commit that still held that folder is [`c5e34ba`](https://github.com/roypadina/PullPing/tree/c5e34bafc42b6357f1812c520e98f13b81966536/windows).

## Support

[Support the project on Ko-fi](https://ko-fi.com/roypadina).

## License

[MIT](LICENSE).
