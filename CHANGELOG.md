# Changelog

All notable changes to PullPing for Windows are documented here.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Added

- Install PullPing for your Windows account with `PullPing-Setup.exe`. PullPing checks for updates and can return to the previous version if an update fails to start.
- Open the PullPing Guide from Settings and report a bug from About without a GitHub account. A report you typed and did not send is back after a quit, an update or a crash.
- Choose whether to share anonymous usage data in Settings.
- Choose whether to share anonymous usage data in Welcome.
- Read or change usage data and automatic update settings with `pullping settings`. A running app applies them at once and a closed app applies them when it starts.
- Click **N new** to see new items from every list and mark them as read. New items come first in Closed and Watching.
- First version of PullPing for Windows, a tray app for GitHub activity, reminders and agent automations.

### Changed

- Old requests and updates on closed pull requests and activity you have already answered now count as read.

### Fixed

- PullPing follows the link that opened it on its first start.
- The filter and account menus say where there are new items.
- A team's review request is told once when only one of your two accounts is in the team.
- With two accounts, a review asked of one by name is told even when the other one's team was asked first, and the items of an account you switch off move to the other one.
