using PadinaKit;

namespace PullPing.App;

/// <summary>The tour pages of GuideContent.swift, in the same order.</summary>
internal static class GuidePages
{
    internal static readonly IReadOnlyList<GuidePage> Tour =
    [
        new()
        {
            Id = "menu-bar", Introduced = "1.0", Title = "PullPing lives in the system tray",
            Text = "Click the tray icon to see what needs you, such as reviews to do and pull requests to fix or merge. The number counts them. Right-click the icon for its menu, where PullPing Guide opens this guide again.",
            Picture = "The tray icon showing 3 and the panel with a review request and a pull request to fix.",
            Art = GuideSamples.TrayAndPanel,
        },
        new()
        {
            Id = "accounts", Introduced = "1.0", Title = "Add your GitHub accounts",
            Text = "In Settings › Accounts, click Add Account… and choose Sign in with GitHub or Personal Access Token. Read-Only lets PullPing read GitHub without posting. You can label each account, and tokens are encrypted for your Windows account.",
            Picture = "The Accounts settings with Personal and Work accounts connected and an Add Account button.",
            Art = GuideSamples.Accounts,
        },
        new()
        {
            Id = "needs-me", Introduced = "1.0", Title = "Needs Me shows whose turn it is",
            Text = "Needs Me lists reviews to do, pull requests to fix or merge, mentions, assignments and items waiting for your reply. A dot marks unread activity. Dismiss takes an item off the list until there’s new activity from someone else.",
            Picture = "Needs Me with a review request, a pull request with changes requested and one ready to merge.",
            Art = GuideSamples.NeedsMe,
        },
        new()
        {
            Id = "notifications", Introduced = "1.0", Title = "A notification tells you what happened",
            Text = "A pop-up at the lower right tells you what happened and shows any next steps. Updates, such as someone merging your pull request, show as banners by default. In Settings › Notifications, choose Off, Banner or Alert for each reason.",
            Picture = "A review request notification with the repository, branch and buttons to open, snooze or dismiss it.",
            Art = GuideSamples.Notification,
        },
        new()
        {
            Id = "pop-up-style", Introduced = "1.0", Title = "Choose how notifications look",
            Text = "In Settings › Pop-ups, pick Island, Hairline or Capsule for each case and click Preview to see it. Island is the default, Hairline has a plain background, and Capsule opens when you point at it. A burst of notifications shares one card.",
            Picture = "Island, Hairline and Capsule notifications beside the Pop-up Style settings, with Preview buttons and Click to expand for groups.",
            Art = GuideSamples.PopupStyles,
        },
        new()
        {
            Id = "window", Introduced = "1.0", Title = "Every list in one window",
            Text = "Click Open Window at the bottom of the panel to see Needs Me and the other lists across accounts or for one account. Activity shows what PullPing saw. Set up whole repositories to follow under Settings › Repositories.",
            Picture = "The Pull Requests window’s sidebar and two pull requests in Needs Me.",
            Art = GuideSamples.MainWindow,
        },
        new()
        {
            Id = "remind-me", Introduced = "1.0", Title = "Put a pull request off until later",
            Text = "Right-click an item and choose Remind Me. At that time it’s new and in Needs Me again, with a notification if notifications are on. Use Snooze Notifications or Mute to keep it quiet instead.",
            Picture = "A pull request’s Remind Me menu with In 1 Hour, In 3 Hours, Tomorrow at 9:00, Next Week at 9:00 and Custom.",
            Art = GuideSamples.Reminder,
        },
        new()
        {
            Id = "agents", Introduced = "1.0", Title = "Hand a pull request to your agent",
            Text = "In Settings › Automations, turn on Run Automations and Handle with Agent. Use it on cards, in item menus and on the notifications you pick to start or resume Claude Code or Codex in a terminal with the pull request in the prompt.",
            Picture = "The Handle with Agent switch and a notification with a Handle with Agent button.",
            Art = GuideSamples.Agents,
        },
    ];

    // What's New starts with the second public Windows version.
    internal static readonly IReadOnlyList<GuidePage> News = [];
}
