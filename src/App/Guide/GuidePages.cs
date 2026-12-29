using PadinaKit;

namespace PullPing.App;

/// <summary>The tour pages of GuideContent.swift, in the same order.</summary>
internal static class GuidePages
{
    internal static readonly IReadOnlyList<GuidePage> Tour =
    [
        new()
        {
            Id = "menu-bar", Introduced = "0.18.0", Title = "PullPing lives in the system tray",
            Text = "Click its icon to see what needs you: reviews to do and your pull requests to fix or merge. The number counts them. Right-click the icon for its menu, where PullPing Guide opens this guide again.",
            Picture = "The tray icon showing 3 and the panel with a review request and a pull request to fix.",
            Art = GuideSamples.TrayAndPanel,
        },
        new()
        {
            Id = "accounts", Introduced = "0.18.0", Title = "Add your GitHub accounts",
            Text = "Settings › Accounts › Add Account signs you in with GitHub or a personal access token; Read-Only lets PullPing read but not post. Add a work account too and label each one. Tokens are encrypted for your Windows account.",
            Picture = "The Accounts settings with Personal and Work accounts connected and an Add Account button.",
            Art = GuideSamples.Accounts,
        },
        new()
        {
            Id = "needs-me", Introduced = "0.18.0", Title = "Needs Me shows whose turn it is",
            Text = "Needs Me lists what waits on you: reviews asked of you, your pull requests to fix or merge, mentions, assignments, and issues waiting for your reply. A dot marks what you haven’t opened. Dismiss takes one off until something new happens.",
            Picture = "Needs Me with a review request, a pull request with changes requested and one ready to merge.",
            Art = GuideSamples.NeedsMe,
        },
        new()
        {
            Id = "notifications", Introduced = "0.18.0", Title = "A notification means it needs you",
            Text = "A pop-up appears at the lower right when something needs you and says what happened and what to do. Updates, such as someone merging your pull request, are banners. Settings › Notifications sets Off, Banner or Alert for each.",
            Picture = "A review request notification with the repository, branch and buttons to open, snooze or dismiss it.",
            Art = GuideSamples.Notification,
        },
        new()
        {
            Id = "pop-up-style", Introduced = "0.18.0", Title = "Choose how notifications look",
            Text = "Every notification is an Island: a card with the repository, branch, what was said and the checks. Two or more at once share one card. Pick Hairline or Capsule per case in Settings › Pop-ups.",
            Picture = "Island, Hairline and Capsule notifications beside the Pop-up Style settings, with Preview buttons and Click to expand for groups.",
            Art = GuideSamples.PopupStyles,
        },
        new()
        {
            Id = "window", Introduced = "0.18.0", Title = "Every list in one window",
            Text = "Open Window at the bottom of the panel shows Needs Me, My Pull Requests, Reviews, Issues, Watching and Closed, for all accounts and each one. Activity lists all PullPing saw. Watching can hold whole repositories (Settings › Repositories).",
            Picture = "The Pull Requests window’s sidebar and two pull requests in Needs Me.",
            Art = GuideSamples.MainWindow,
        },
        new()
        {
            Id = "remind-me", Introduced = "0.18.0", Title = "Put a pull request off until later",
            Text = "Right-click a row and choose Remind Me: at that time it is new and in Needs Me again, with a notification. Snooze Notifications and Mute keep it quiet instead.",
            Picture = "A pull request’s Remind Me menu with In 1 Hour, In 3 Hours, Tomorrow at 9:00, Next Week at 9:00 and Custom.",
            Art = GuideSamples.Reminder,
        },
        new()
        {
            Id = "agents", Introduced = "0.18.0", Title = "Hand a pull request to your agent",
            Text = "Turn on Handle with Agent in Settings › Automations, and it appears on the panel’s cards, the notifications you pick and the pull request’s menu. A click starts Claude Code or Codex in a terminal, with the pull request in the prompt. Use pullping settings describe in a terminal to read settings, including update and usage data choices.",
            Picture = "The Handle with Agent switch and a notification with a Handle with Agent button.",
            Art = GuideSamples.Agents,
        },
    ];

    // What's New starts with the second public Windows version.
    internal static readonly IReadOnlyList<GuidePage> News = [];
}
