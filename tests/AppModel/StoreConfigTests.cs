namespace PullPing.Tests;

/// <summary>The app beside the `pullping` command: one preferences store in memory, both writing it.</summary>
public sealed class StoreConfigTests
{
    private static void Command(Prefs prefs, params string[] line)
    {
        var result = AutomationCLI.Run(line, new AutomationStore(null), new Dictionary<string, string>(), DateTimeOffset.UtcNow, prefs: prefs);
        Assert.True(result.Status == 0, result.Error);
    }

    private static (Store Store, Prefs Prefs) Both()
    {
        var world = Fixtures.SampleStore();
        var prefs = Prefs.Memory((DefaultsKey.Settings, world.Settings.ToJson()), (DefaultsKey.Accounts, Json.Array(world.Accounts.Select(x => x.ToJson()))));
        return (new(world.State, world.Accounts, world.Settings, prefs: prefs), prefs);
    }

    /// <summary>With what the two commands write; the next one runs the commands themselves.</summary>
    [Fact]
    public void AChangeFromOutsideReachesTheAppAndNeitherLosesTheOthers()
    {
        var (store, prefs) = Both();
        prefs.Save(store.Settings with { UpdateKindsByRepo = ValueMap.Of<string, ValueSet<EventKind>>(("octo-org/widgets", [EventKind.Merged])) }, store.Settings);
        prefs.Save([store.Accounts[0] with { Enabled = false }, store.Accounts[1]], store.Accounts);
        Check(store, prefs);
    }

    [Fact]
    public void TestACommandReachesTheAppAndNeitherLosesTheOthersChange()
    {
        var (store, prefs) = Both();
        Command(prefs, "settings", "set", "updateKindsByRepo", """{"octo-org/widgets":["merged"]}""", "--merge");
        Command(prefs, "accounts", "disable", store.Accounts[0].Login);
        Check(store, prefs);
    }

    private static void Check(Store store, Prefs prefs)
    {
        Assert.Empty(store.Settings.UpdateKindsByRepo);  // not told yet
        // The app saves before it was told: another entry of the same object, and another field of the same account.
        store.Settings = store.Settings with { UpdateKindsByRepo = store.Settings.UpdateKindsByRepo.SetItem("octo-org/api", []) };
        store.ChangeAccount(store.Accounts[0].Id, x => x with { Label = "Work" });
        Assert.Equal(ValueMap.Of<string, ValueSet<EventKind>>(("octo-org/widgets", [EventKind.Merged]), ("octo-org/api", [])), prefs.Settings.UpdateKindsByRepo);
        Assert.Equal(("Work", false), (prefs.Accounts[0].Label, prefs.Accounts[0].Enabled));

        prefs.Changed = false;
        store.PickUp();
        Assert.Equal(prefs.Settings, store.Settings);
        Assert.False(store.Accounts[0].Enabled);
        Assert.False(prefs.Changed, "taking a change in writes nothing: that could undo the next one");
    }

    [Fact]
    public void AKitSaveThatFailsKeepsTheRequestsAndRetriesTheLatestChoices()
    {
        using var folder = new TestFolder();
        var places = StoreFiles.In(folder.Path);
        var store = new Store(new StateStore(null), [], new(), places);
        var now = DateTimeOffset.UtcNow;
        new StateRequest(StateRequest.Actions.KitSettings, "", now,
            Switches: ValueMap.Of((KitSettings.Usage, true), (KitSettings.Checks, false))).Enqueue(places.Requests);
        new StateRequest(StateRequest.Actions.KitSettings, "", now,
            Switches: ValueMap.Of((KitSettings.Usage, false))).Enqueue(places.Requests);

        Assert.True(store.TakeSettingsRequests());
        Assert.Equal(2, StateRequest.Pending(places.Requests).Count);
        var tries = 0;
        var applications = 0;
        store.SupportsKitSetting = _ => true;
        store.SaveKitReceipts = _ => ++tries >= 2;
        store.ApplyKitSettings = switches =>
        {
            Assert.Equal(ValueMap.Of((KitSettings.Usage, false), (KitSettings.Checks, false)), switches);
            applications++;
        };
        Assert.True(store.TakeSettingsRequests());
        Assert.Equal(2, StateRequest.Pending(places.Requests).Count);
        Assert.True(store.TakeSettingsRequests());
        Assert.Empty(StateRequest.Pending(places.Requests));
        Assert.Equal(1, applications);
    }

    [Fact]
    public void UnreadableQueueOrHeldLockBlocksTheUsageCheck()
    {
        using var folder = new TestFolder();
        var places = StoreFiles.In(folder.Path);
        var store = new Store(new StateStore(null), [], new(), places);
        store.ApplyKitSettings = _ => { };
        Assert.True(store.TakeSettingsRequests());
        folder.Write("not a directory", "requests");
        Assert.False(store.TakeSettingsRequests());
        File.Delete(places.Requests);
        new StateRequest(StateRequest.Actions.KitSettings, "", DateTimeOffset.UtcNow,
            Switches: ValueMap.Of((KitSettings.Usage, false))).Enqueue(places.Requests);
        using (StateRequest.TryLockSettings(places.Requests, TimeSpan.Zero))
            Assert.False(store.TakeSettingsRequests());
        Assert.True(store.TakeSettingsRequests());
    }

    [Fact]
    public void ADeferredSwitchSurvivesRestartWithoutReplayingTheAppliedChoice()
    {
        using var folder = new TestFolder();
        var places = StoreFiles.In(folder.Path);
        var request = new StateRequest(StateRequest.Actions.KitSettings, "", DateTimeOffset.UtcNow,
            Switches: ValueMap.Of((KitSettings.Usage, true), (KitSettings.Checks, false)));
        request.Enqueue(places.Requests);
        var store = new Store(new StateStore(null), [], new(), places)
        {
            SupportsKitSetting = key => key == KitSettings.Usage,
            ApplyKitSettings = switches => Assert.True(Assert.Single(switches).Value),
            SaveKitReceipts = _ => true,
        };
        Assert.True(store.TakeSettingsRequests());
        Assert.Single(StateRequest.Pending(places.Requests));
        var next = new Store(new StateStore(null), [], new(), places)
        {
            KitReceipts = store.KitReceipts,
            SupportsKitSetting = _ => true,
            ApplyKitSettings = switches => Assert.Equal(ValueMap.Of((KitSettings.Checks, false)), switches),
            SaveKitReceipts = _ => true,
        };
        Assert.True(next.TakeSettingsRequests());
        Assert.Empty(StateRequest.Pending(places.Requests));
    }

    // The logic of the Mac's `WatchEverythingTests`: repositories at level Everything. Its agent button needs part 2 (`AgentStepTests`), its test of the open
    // Repositories page a window.

    /// <summary>Someone else's pull request in a repository I only watch.</summary>
    private static TrackedPR Watched(Store store, EventKind kind = EventKind.Comment) => new("PR_90", store.Accounts[0].Id, store.Now.Plus(-86_400))
    {
        Repo = "octo-org/website", Number = 90, Title = "Add a dark theme", AuthorLogin = "sam", FoundByList = true, Everything = true, Ci = CIState.Success,
        Url = new("https://github.com/octo-org/website/pull/90"), UpdatedAt = store.Now.Plus(-240),
        Events = [new($"x-{kind.Raw()}", "PR_90", kind, "erin", store.Now.Plus(-240), "Looks good on my side.", null, false)],
    };

    [Fact]
    public void Test_theDotFollowsTheChecklist()
    {
        var store = Fixtures.SampleStore();
        int Dot(EventKind kind = EventKind.Comment, bool everything = true)
        {
            var pr = Watched(store, kind) with { Everything = everything };
            store.SetTracked(x => x.Prs = ValueMap.Of((pr.Id, pr)));
            return store.NewCount;
        }
        store.Settings = store.Settings with { UpdateKinds = [EventKind.Comment] };
        Assert.Equal(1, Dot());
        Assert.Equal(0, Dot(EventKind.Labeled));  // not ticked
        Assert.Equal(0, Dot(everything: false));  // New Items
        store.Settings = store.Settings with { UpdateKindsByRepo = ValueMap.Of<string, ValueSet<EventKind>>(("octo-org/website", [EventKind.Labeled])) };
        Assert.Equal(0, Dot());  // the repository's own list
        Assert.Equal(1, Dot(EventKind.Labeled));
    }

    [Fact]
    public void Test_theirOwnSectionInWatching()
    {
        var store = Fixtures.SampleStore();
        store.SetTracked(x => x.Prs = x.Prs.SetItem("PR_90", Watched(store)));
        var sections = Filter.Watching.Sections(store.PrsIn(Scope.All, Filter.Watching));
        Assert.Equal(["", "In Watched Repositories"], sections.Select(x => x.Title));
        Assert.Equal(["PR_90"], sections[^1].Prs.Select(x => x.Id));
        Assert.DoesNotContain(store.PrsIn(Scope.All, Filter.NeedsMe), x => x.Id == "PR_90");
    }

    /// <summary>Settings, Open With, Add: what loading would drop must not vanish without a word.</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void EveryAddedTargetIsThereAfterLoading(int times)
    {
        foreach (var launcher in RawValue.All<Launcher>())
        {
            using var folder = new TestFolder();
            var files = StoreFiles.In(folder.Path);
            Store Open() => new(new StateStore(null), [Fixtures.Personal], new(), files, new() { Notifications = new FakePanels(), Windows = new FakeWindows() });
            var store = Open();
            var before = store.AutomationFile.Targets.Count;
            for (var n = 0; n < times; n++)
                Assert.True(AutomationsText.SaveTarget(store, store.AutomationFile.NewTarget(launcher, "wt.exe {script}")), $"{launcher}");
            var loaded = Open().AutomationFile.Targets;
            Assert.Equal(before + times, loaded.Count);
            Assert.Equal(times, loaded.Skip(before).Count(x => x.Launcher == launcher));
            Assert.True(AutomationsText.SaveTarget(store, loaded[^1] with { Name = "Mine" }));  // Edit
            Assert.Equal("Mine", Open().AutomationFile.Targets[^1].Name);
        }
    }

    [Fact]
    public void AFullOpenWithListSaysSo()
    {
        using var folder = new TestFolder();
        var store = new Store(new StateStore(null), [Fixtures.Personal], new(), StoreFiles.In(folder.Path), new() { Notifications = new FakePanels(), Windows = new FakeWindows() });
        while (store.AutomationFile.Targets.Count < LaunchTarget.MaxCount) Assert.True(AutomationsText.SaveTarget(store, store.AutomationFile.NewTarget(Launcher.WindowsTerminal)));
        Assert.False(AutomationsText.SaveTarget(store, store.AutomationFile.NewTarget(Launcher.WindowsTerminal)));
        Assert.Equal(LaunchTarget.MaxCount, store.AutomationFile.Targets.Count);
    }
}
