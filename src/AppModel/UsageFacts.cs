using System.Globalization;

namespace PullPing;

/// <summary>What the anonymous usage report and a bug report say about this app. Names and values as on the Mac (UsageSettings.swift).</summary>
internal static class UsageFacts
{
    internal static IReadOnlyDictionary<string, string> Settings(Store store)
    {
        var s = store.Settings;
        var file = store.AutomationFile;
        var handler = store.Handler;
        var rules = store.Rules;
        var hooks = store.Hooks;
        var all = rules.Concat(hooks);
        var limit = file.LimitOf(Limit.MaxRunsPerPR);
        var values = new Dictionary<string, string>
        {
            ["accounts"] = Bucket(store.Accounts.Count),
            ["pollMinutes"] = Number(s.PollIntervalMinutes),
            ["notifications"] = Flag(s.NotificationsEnabled),
            ["sound"] = Flag(s.PlaySound),
            ["autoHide"] = Number(s.AutoHideSeconds),
            ["reminderMinutes"] = Number(s.ReminderMinutes),
            ["inboxLayout"] = s.InboxLayout.Raw(),
            ["badgeMode"] = s.BadgeMode.Raw(),
            ["menuBarIcon"] = Flag(store.TrayIconShown),
            ["menuBarDot"] = Flag(s.MenuBarDot),
            ["phonePush"] = Flag(s.NtfyTopic.Length != 0),
            ["phoneSelfHosted"] = Flag(s.NtfyTopic.Length != 0 && s.NtfyServer != "https://ntfy.sh"),
            ["trackIssues"] = Flag(s.TrackIssues),
            ["watchOwnedIssues"] = Flag(s.WatchOwnedIssues),
            ["trackPullRequests"] = Flag(s.TrackPullRequests),
            ["everythingInMine"] = Flag(s.EverythingInMine),
            ["everythingRepos"] = Bucket(s.EverythingRepos.Count),
            ["watchedRepos"] = Bucket(s.WatchedIssueRepos.Count),
            ["excludedRepos"] = Bucket(s.ExcludedIssueRepos.Count),
            ["ignoreBots"] = Flag(s.IgnoreBots),
            ["trackDiscussions"] = Flag(s.TrackDiscussions),
            ["countBotIssues"] = Flag(s.CountBotIssues),
            ["updateKinds"] = Bucket(s.UpdateKinds.Count),
            ["updatesByRepo"] = Bucket(s.UpdateKindsByRepo.Count),
            ["updatesStyle"] = s.NeedStyle(NeedReason.Update).Raw(),
            ["singleKeyShortcuts"] = Flag(s.SingleKeyShortcuts),
            ["groupAlwaysExpanded"] = Flag(s.GroupRows == GroupRows.AlwaysExpanded),
            ["sessionCleanup"] = Flag(s.SessionCleanup),
            ["activityDays"] = Number(s.ActivityDays),
            ["retentionDays"] = Number(s.RetentionDays),
            ["automations"] = Flag(store.AutomationsEnabled),
            ["rules"] = Bucket(rules.Count),
            ["launchAtLogin"] = Flag(store.Windows.OpensAtLogin),
            ["markRead"] = Number(s.MarkReadSeconds),
            ["sessionDays"] = Number(s.SessionCleanupDays),
            ["autoRuns"] = Bucket(s.AutoRunsPerPoll),
            ["paused"] = Flag(s.IsPaused(store.Clock.Now)),
            ["needDefault"] = Flag(s.NeedStyles == AppSettings.DefaultNeedStyles),
            ["needAlerts"] = Bucket(NeedReason.NotifyOrder.Count(x => s.NeedStyle(x) == NotificationStyle.Alert)),
            ["needOff"] = Bucket(NeedReason.NotifyOrder.Count(x => s.NeedStyle(x) == NotificationStyle.Off)),
            ["badgeReasons"] = s.BadgeReasons == Attention.Counted ? "all" : "custom",
            ["phoneMine"] = Bucket(s.PhoneMine.Count),
            ["phoneOthers"] = Bucket(s.PhoneOthers.Count),
            ["phoneToken"] = Flag(store.NtfyToken.Length != 0),
            ["phoneFallback"] = Flag(store.NtfyFallbackURL.Length != 0),
            ["accountsOff"] = Bucket(store.Accounts.Count(x => !x.Enabled)),
            ["accountsOAuth"] = Flag(store.Accounts.Any(x => x.AuthKind == AuthKind.Oauth)),
            ["handlerOn"] = Flag(handler.Enabled),
            ["handlerAgent"] = handler.Agent.Raw(),
            ["handlerMode"] = handler.Mode.Raw(),
            ["autoFocus"] = file.AutoFocus.Raw(),
            ["findSessions"] = Flag(file.FindSessions),
            ["background"] = Flag(file.Background.Enabled),
            ["bgDailyCap"] = Choice(file.Background.DailyCap == BackgroundSettings.DefaultDailyCap),
            ["openTargets"] = Bucket(file.Targets.Count),
            ["openWith"] = file.Targets.FirstOrDefault()?.Launcher is { } launcher && launcher != Launcher.Console ? launcher.Raw() : "terminal",
            ["customPrompts"] = Bucket(file.ScenarioPrompts.Count),
            ["repoFolders"] = Choice(file.RepoFolders == new RepoFolders()),
            ["rulesAuto"] = Bucket(rules.Count(x => x.Mode == RunMode.Auto)),
            ["rulesBackground"] = Bucket(rules.Count(x => x.Background is not null)),
            ["rulesDiscussions"] = Bucket(rules.Count(x => x.AppliesTo.Contains(AutomationTarget.Discussions))),
            ["rulesWatched"] = Bucket(rules.Count(x => x.AppliesTo.Contains(AutomationTarget.Watched))),
            ["rulesDelay"] = Bucket(rules.Count(x => x.DelayMinutes > 0)),
            ["limitRuns"] = limit >= Limits.None ? "none" : Choice(limit == Limit.MaxRunsPerPR.BuiltIn),
            ["limitsChanged"] = Bucket(file.Limits?.Count ?? 0),
            ["limitsOwn"] = Bucket(all.Append(handler).Count(x => Limits.Own.Any(l => x.Own(l) is not null))),
            ["limitsNone"] = Bucket(all.Count(x => x.Own(Limit.MaxRunsPerPR) >= Limits.None)),
            ["rulesCodex"] = Flag(rules.Any(x => x.Agent == AgentKind.Codex)),
            ["rulesOff"] = Bucket(rules.Count(x => !x.Enabled)),
            ["hooks"] = Bucket(hooks.Count),
            ["focusShowRules"] = Bucket(all.Count(x => x.Focus == OpenFocus.Show)),
            ["focusKeepRules"] = Bucket(all.Count(x => x.Focus == OpenFocus.Keep)),
            ["handlerFocus"] = handler.Focus?.Raw() ?? "default",
        };
        foreach (var one in RawValue.All<PopupCase>()) values["style" + one] = s.AlertStyleFor(one).Raw();
        return values;
    }

    internal static IReadOnlyList<string> Diagnostics(Store store) =>
        [$"Accounts: {store.Accounts.Count}", $"Phone push: {On(store.Settings.NtfyTopic.Length != 0)}",
            $"Agent rules: {On(store.AutomationsEnabled)}"];

    internal static void CountPopupAction(IWindows windows, ActivityEntry.UsageAction usage)
    {
        var name = usage switch
        {
            ActivityEntry.UsageAction.Open or ActivityEntry.UsageAction.OpenApp => "popupOpened",
            ActivityEntry.UsageAction.Snooze => "popupSnoozed",
            ActivityEntry.UsageAction.Mute => "popupMuted",
            _ when usage.Ignored => "popupClosed",
            _ => null,
        };
        if (name is not null) windows.Count(name);
    }

    private static string Flag(bool value) => value ? "true" : "false";
    private static string Choice(bool standard) => standard ? "default" : "custom";
    private static string On(bool value) => value ? "on" : "off";
    private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);
    private static string Bucket(int n) => n switch
    {
        0 => "0", >= 1 and <= 2 => "1-2", >= 3 and <= 5 => "3-5", >= 6 and <= 10 => "6-10", _ => "11+",
    };
}
