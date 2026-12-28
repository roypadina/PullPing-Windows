namespace PullPing.Tests;

public sealed class UsageFactsTests
{
    // app-feedback-relay/config/pullping-windows.json
    private static readonly string[] Allowed =
    [
        "accounts", "pollMinutes", "notifications", "sound", "autoHide", "reminderMinutes", "inboxLayout",
        "badgeMode", "menuBarIcon", "menuBarDot", "phonePush", "phoneSelfHosted", "trackIssues", "watchOwnedIssues",
        "watchedRepos", "excludedRepos", "ignoreBots", "singleKeyShortcuts", "groupAlwaysExpanded", "sessionCleanup", "activityDays",
        "retentionDays", "automations", "rules", "launchAtLogin", "styleReview", "styleFix", "styleDirect",
        "styleReady", "styleComments", "styleUpdate", "styleNote", "installSource", "updateChecks", "autoInstall",
        "skippedVersion", "markRead", "sessionDays", "autoRuns", "paused", "needDefault", "needAlerts",
        "needOff", "badgeReasons", "phoneMine", "phoneOthers", "phoneToken", "phoneFallback", "accountsOff",
        "accountsOAuth", "handlerOn", "handlerAgent", "handlerMode", "autoFocus", "findSessions", "background",
        "bgDailyCap", "openTargets", "openWith", "customPrompts", "repoFolders", "rulesAuto", "rulesBackground",
        "rulesCodex", "rulesOff", "hooks", "focusShowRules", "focusKeepRules", "handlerFocus", "trackDiscussions",
        "updateKinds", "updatesStyle", "rulesDelay", "countBotIssues", "updatesByRepo", "rulesDiscussions", "trackPullRequests",
        "everythingInMine", "everythingRepos", "rulesWatched", "limitRuns", "limitsChanged", "limitsOwn", "limitsNone"
    ];

    [Fact]
    public void SettingsMatchTheMacDefaults()
    {
        var store = new Store(new StateStore(null), [], new());
        var expected = """
            accounts=0 pollMinutes=3 notifications=true sound=true autoHide=8 reminderMinutes=60
            inboxLayout=unified badgeMode=needsMe menuBarIcon=true menuBarDot=true phonePush=false phoneSelfHosted=false
            trackIssues=true watchOwnedIssues=true trackPullRequests=false everythingInMine=false everythingRepos=0
            watchedRepos=0 excludedRepos=0 ignoreBots=false trackDiscussions=false countBotIssues=false updateKinds=6-10
            updatesByRepo=0 updatesStyle=banner singleKeyShortcuts=true groupAlwaysExpanded=false sessionCleanup=true
            activityDays=30 retentionDays=3 automations=true rules=0 launchAtLogin=false markRead=0 sessionDays=14 autoRuns=3-5
            paused=false needDefault=true needAlerts=6-10 needOff=0 badgeReasons=all phoneMine=0 phoneOthers=0 phoneToken=false
            phoneFallback=false accountsOff=0 accountsOAuth=false handlerOn=false handlerAgent=claude handlerMode=ask autoFocus=keep
            findSessions=false background=false bgDailyCap=default openTargets=1-2 openWith=terminal customPrompts=0 repoFolders=default
            rulesAuto=0 rulesBackground=0 rulesDiscussions=0 rulesWatched=0 rulesDelay=0 limitRuns=default limitsChanged=0 limitsOwn=0
            limitsNone=0 rulesCodex=false rulesOff=0 hooks=0 focusShowRules=0 focusKeepRules=0 handlerFocus=default
            styleReview=island styleFix=island styleDirect=island styleReady=island styleComments=island styleUpdate=island styleNote=island
            """.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Select(x => x.Split('=')).ToDictionary(x => x[0], x => x[1]);
        var values = Check(store);
        Assert.Equal(expected.OrderBy(x => x.Key), values.OrderBy(x => x.Key));
        Assert.Equal(["Accounts: 0", "Phone push: off", "Agent rules: on"], UsageFacts.Diagnostics(store));
    }

    [Fact]
    public void SampleStoreSettingsFitTheRelay()
    {
        var store = Fixtures.SampleStore();
        var values = Check(store);
        Assert.Equal("1-2", values["accounts"]);
        Assert.Equal("true", values["trackDiscussions"]);
        Assert.Equal("1-2", values["excludedRepos"]);
        Assert.Equal(["Accounts: 2", "Phone push: off", "Agent rules: on"], UsageFacts.Diagnostics(store));
        AssertNoText(store, Fixtures.Personal.Login, Fixtures.Work.Login, "octo-org/legacy");
    }

    [Fact]
    public void EnabledSettingsReportBucketsAndChoicesWithoutUserText()
    {
        const string login = "fixture-account", repo = "octo-org/widgets", topic = "fixture-topic", address = "https://push.example.invalid";
        var odd = new string('x', 300);
        var windows = new FakeWindows { OpensAtLogin = true };
        var store = new Store(new StateStore(null), [new(login, label: odd, enabled: false, authKind: AuthKind.Oauth)], new()
        {
            PollIntervalMinutes = int.MinValue, AutoHideSeconds = int.MaxValue, ReminderMinutes = int.MinValue,
            ActivityDays = int.MaxValue, RetentionDays = int.MinValue, MarkReadSeconds = int.MaxValue,
            SessionCleanupDays = int.MaxValue, AutoRunsPerPoll = int.MaxValue, PausedUntil = DateTimeOffset.MaxValue,
            TrackPullRequests = true, TrackDiscussions = true, CountBotIssues = true, EverythingInMine = true, IgnoreBots = true,
            InboxLayout = InboxLayout.PerAccount, BadgeMode = BadgeMode.AllUnread, BadgeReasons = [],
            NeedStyles = ValueMap.Of((NeedReason.Update, NotificationStyle.Off)), GroupRows = GroupRows.AlwaysExpanded,
            EverythingRepos = [repo], WatchedIssueRepos = [repo], ExcludedIssueRepos = [repo],
            UpdateKinds = [EventKind.Merged], UpdateKindsByRepo = ValueMap.Of((repo, (ValueSet<EventKind>)[EventKind.Merged])),
            PhoneMine = [EventKind.Merged], PhoneOthers = [EventKind.Comment], NtfyServer = address, NtfyTopic = topic,
            AlertStyles = ValueMap.Of((PopupCase.Fix, AlertStyle.Capsule)),
        }, seams: new() { Windows = windows });
        store.TrayIconShown = false;
        store.NtfyToken = "fixture-token";
        store.NtfyFallbackURL = "https://fallback.example.invalid";
        store.MutateAutomationFile(file =>
        {
            file.Targets = [new("test", odd, Launcher.WindowsTerminal, odd)];
            file.Handler = file.Handler with { Enabled = true, Mode = RunMode.Auto, Agent = AgentKind.Codex, Focus = OpenFocus.Keep };
            file.FindSessions = true;
            file.AutoFocus = OpenFocus.Show;
            file.Background = new() { Enabled = true, DailyCap = int.MaxValue };
            file.RepoFolders = new() { Fallback = odd };
            file.ScenarioPrompts = ValueMap.Of(("review", odd));
            file.Automations = [new(odd, [EventKind.CiFailed], odd, odd)
            {
                Mode = RunMode.Auto, Agent = AgentKind.Codex, Enabled = false, Focus = OpenFocus.Show, DelayMinutes = 5,
                AppliesTo = [AutomationTarget.Discussions, AutomationTarget.Watched], MaxRunsPerPR = Limits.None,
                Background = BackgroundAction.Review, Repos = [repo], Actors = [login],
            }];
            file.SetLimit(Limit.MaxRunsPerPR, Limits.None);
        });

        var values = Check(store);
        Assert.Equal("windowsTerminal", values["openWith"]);
        Assert.Equal("11+", values["autoRuns"]);
        Assert.Equal("-2147483648", values["pollMinutes"]);
        Assert.Equal("2147483647", values["autoHide"]);
        Assert.Equal("true", values["paused"]);
        Assert.Equal("true", values["launchAtLogin"]);
        Assert.Equal("false", values["menuBarIcon"]);
        Assert.Equal("true", values["phoneSelfHosted"]);
        Assert.Equal("true", values["phoneToken"]);
        Assert.Equal("true", values["phoneFallback"]);
        Assert.Equal("true", values["accountsOAuth"]);
        Assert.Equal("1-2", values["accountsOff"]);
        Assert.Equal("custom", values["bgDailyCap"]);
        Assert.Equal("keep", values["handlerFocus"]);
        Assert.Equal("1-2", values["rulesBackground"]);
        Assert.Equal("1-2", values["rulesDiscussions"]);
        Assert.Equal("1-2", values["rulesWatched"]);
        Assert.Equal("1-2", values["limitsNone"]);
        Assert.Equal("none", values["limitRuns"]);
        Assert.Equal("off", values["updatesStyle"]);
        Assert.Equal("capsule", values["styleFix"]);
        Assert.Equal(["Accounts: 1", "Phone push: on", "Agent rules: on"], UsageFacts.Diagnostics(store));
        AssertNoText(store, login, repo, topic, address, odd, "fixture-token", "https://fallback.example.invalid");
    }

    [Fact]
    public void APopupNobodySawIsNotCounted()
    {
        using var folder = new TestFolder();
        var panels = new FakePanels { Hidden = true };
        var windows = new FakeWindows();
        var store = new Store(new StateStore(null), [Fixtures.Personal], new(), StoreFiles.In(folder.Path), new() { Notifications = panels, Windows = windows });
        panels.Store = store;
        var model = Fixtures.Sample(PopupCase.Review, store.Now);
        var popup = new PopupRequest(model.Pr with { AccountID = Fixtures.Personal.Id }, model.Events, true, null, 8, []);
        panels.Show(popup);
        panels.CloseCurrent();
        Assert.Empty(windows.Counts);
        panels.Show(popup);
        panels.Uncover();  // the full screen program ended while it waited
        panels.Uncover();
        panels.CloseCurrent();
        Assert.Equal(new Dictionary<string, int> { ["popupsShown"] = 1, ["popupClosed"] = 1 }, windows.Counts);
    }

    [Fact]
    public void PopupCountsOneAppearanceAndItsFirstOutcome()
    {
        using var folder = new TestFolder();
        var panels = new FakePanels();
        var windows = new FakeWindows();
        var store = new Store(new StateStore(null), [Fixtures.Personal], new(), StoreFiles.In(folder.Path),
            new() { Notifications = panels, Windows = windows });
        panels.Store = store;
        var model = Fixtures.Sample(PopupCase.Review, store.Now);
        var pr = model.Pr with { AccountID = Fixtures.Personal.Id };
        store.SetTracked(state => state.Prs = state.Prs.SetItem(pr.Id, pr));
        var popup = new PopupRequest(pr, model.Events, true, null, 8, []);
        panels.Preview(PopupCase.Review, AlertStyle.Island);
        panels.CloseCurrent();
        panels.Note("Fixture note", "Fixture words", Guid.NewGuid(), []);
        panels.CloseCurrent();
        Assert.Empty(windows.Counts);

        panels.Show(popup);
        panels.Show(popup);  // coalescing on the same item
        panels.Content(panels.Current!).Primary!.Run!.Run();
        panels.Show(popup);
        Menu().Single(x => x.Run?.Key == $"snooze|{pr.Id}|{Snooze.Minutes15}").Run!.Run();
        panels.Show(popup with { SnoozedAt = store.Now });  // a fresh appearance, although the receipt did not count it again
        Menu().Single(x => x.Run?.Key == $"mute|{pr.Id}").Run!.Run();
        panels.Show(popup);
        panels.CloseCurrent();

        Assert.Equal(new Dictionary<string, int>
        {
            ["popupsShown"] = 4, ["popupOpened"] = 1, ["popupSnoozed"] = 1, ["popupMuted"] = 1, ["popupClosed"] = 1,
        }, windows.Counts);

        ValueList<MenuEntry> Menu() => panels.Content(panels.Current!).Actions.Single(x => x.Title == "Snooze").Menu!.Make();
    }

    private static IReadOnlyDictionary<string, string> Check(Store store)
    {
        var values = UsageFacts.Settings(store);
        Assert.All(values, pair =>
        {
            Assert.Contains(pair.Key, Allowed);
            Assert.Matches(@"\A[A-Za-z0-9+.-]{1,16}\z", pair.Value);
        });
        Assert.DoesNotContain(values.Keys, key => key is "installSource" or "updateChecks" or "autoInstall" or "skippedVersion");
        return values;
    }

    private static void AssertNoText(Store store, params string[] privateText)
    {
        var report = string.Join("\n", UsageFacts.Settings(store).Select(x => $"{x.Key}={x.Value}").Concat(UsageFacts.Diagnostics(store)));
        Assert.All(privateText, value => Assert.DoesNotContain(value, report));
    }
}
