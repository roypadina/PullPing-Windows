# Security Policy

## Reporting a Vulnerability

PullPing for Windows stores GitHub access tokens on your PC and uses them to call
the GitHub API. Please keep security reports private.

Use [GitHub private vulnerability reporting](https://github.com/roypadina/PullPing-Windows/security/advisories/new)
(**Security → Report a vulnerability**).

You'll get an acknowledgement within a few days. Once a fix is available it will be
released and the report disclosed, with credit unless you prefer otherwise.

If you think a personal access token has leaked, revoke it on GitHub under
**Settings → Developer settings → Personal access tokens**.

## Scope

- **Secrets.** GitHub access and refresh tokens and optional ntfy secrets are stored in
  files encrypted for your Windows account with Windows Data Protection API (DPAPI).
- **Network.** GitHub API requests, device sign-in and optional ntfy notifications.
- **`pullping://` links.** The handler accepts `open`, `open?pr=`, `refresh` and
  `settings` and acts on PullPing's own state.
- **Background runs.** Claude Code uses read-only file tools. PullPing checks
  its draft output and posts a review on the reviewed commit, or a comment on an
  issue or discussion, only when you click Post.
- **Local data.** Settings, tracked items, activity and automation files are kept
  under `%LOCALAPPDATA%\PullPing`. This includes data the app and command share with
  linked agent sessions.

See [Privacy](README.md#privacy) for local files and data sent over the network.
