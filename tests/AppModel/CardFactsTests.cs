namespace PullPing.Tests;

public sealed class CardFactsTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);
    private static readonly Account Account = new("fixture-account");

    private static TrackedPR Pr(Role role = Role.Author) => new("PR_1", Account.Id, Now) { Roles = [role] };
    private static PREvent Event(EventKind kind, bool own = false, string id = "e") =>
        new(id, "PR_1", kind, own ? Account.Login : "fixture-reviewer", Now, "", null, own);

    [Fact]
    public void MomentIsAMergeOrApprovalOfYours()
    {
        Assert.Equal(CardFacts.Moments.Success, CardFacts.Moment(Event(EventKind.Merged), Pr()));
        Assert.Equal(CardFacts.Moments.Success, CardFacts.Moment(Event(EventKind.Merged, own: true), Pr()));
        Assert.Equal(CardFacts.Moments.Success, CardFacts.Moment(Event(EventKind.ReviewApproved), Pr()));
        Assert.Null(CardFacts.Moment(Event(EventKind.ReviewApproved, own: true), Pr()));
        Assert.Null(CardFacts.Moment(Event(EventKind.Merged), Pr(Role.Reviewer)));
        Assert.Null(CardFacts.Moment(Event(EventKind.Comment), Pr()));
        Assert.Null(CardFacts.Moment(Event(EventKind.Merged) with { Seeded = true }, Pr()));
        Assert.Null(CardFacts.Moment(Event(EventKind.Closed), Pr() with { IsIssue = true }));
    }

    [Fact]
    public void TroubleOnYoursIsStress()
    {
        Assert.Equal(CardFacts.Moments.Stress, CardFacts.Moment(Event(EventKind.CiFailed), Pr() with { Ci = CIState.Failure }));
        Assert.Equal(CardFacts.Moments.Stress, CardFacts.Moment(Event(EventKind.ReviewChangesRequested), Pr()));
        Assert.Null(CardFacts.Moment(Event(EventKind.CiFailed), Pr(Role.ReviewRequested)));
        Assert.Equal(CardFacts.Moments.Stress, CardFacts.Moment(Event(EventKind.Conflicts), Pr()));
        Assert.Null(CardFacts.Moment(Event(EventKind.ReviewChangesRequested, own: true), Pr()));
    }

    [Fact]
    public void CalmMeansNoReviewAskedAndNothingToFix()
    {
        Assert.True(CardFacts.Calm([]));
        Assert.True(CardFacts.Calm([Pr(), Pr(Role.TeamReviewRequested)]));
        Assert.False(CardFacts.Calm([Pr(Role.ReviewRequested)]));
        var failing = Pr() with { Ci = CIState.Failure };
        Assert.False(CardFacts.Calm([failing]));
        Assert.True(CardFacts.Calm([failing with { Muted = true }]));
        Assert.False(CardFacts.Calm([Pr() with { Events = [Event(EventKind.Reminder)] }]));
    }

    [Fact]
    public void KeptQuietCountsSilencedBots()
    {
        var bot = Event(EventKind.CiPassed, own: true, id: "bot") with { Bot = true };
        var seeded = bot with { Id = "seeded", Seeded = true };
        var others = Event(EventKind.Comment, id: "other");
        var mine = Event(EventKind.Comment, own: true, id: "mine");
        var asked = Event(EventKind.ReviewChangesRequested, id: "asked");
        var pinged = Event(EventKind.Comment, id: "pinged");
        PREvent[] all = [bot, seeded, others, mine, asked, pinged];
        Assert.Equal(1, CardFacts.KeptQuiet(all, Pr(), [pinged]));
        Assert.Equal(3, CardFacts.KeptQuiet(all, Pr(Role.Reviewer), [pinged]));
        Assert.Equal(0, CardFacts.KeptQuiet([mine, seeded, pinged], Pr(Role.Reviewer), [pinged]));
    }

    [Fact]
    public void AgentRunsStarted()
    {
        var pr = Pr();
        var rule = new Automation("Fix CI", [EventKind.CiFailed], "~");
        var ok = ActivityEntry.OfRun(rule, pr, Account.Login, null, null, Now);
        var failed = ActivityEntry.OfRun(rule, pr, Account.Login, null, "boom", Now);
        var started = Background(ActivityEntry.Stages.Started);
        var ready = Background(ActivityEntry.Stages.Ready);
        var posted = Background(ActivityEntry.Stages.Posted);
        var setting = ActivityEntry.OfSetting("Background Runs", "Turned on", "", Now);
        var handler = ok with { Kind = ActivityEntry.Kinds.Handler };
        Assert.Equal(2, CardFacts.AgentRunsStarted([ok, failed, started, ready, posted, setting, handler]));
        Assert.Equal(0, CardFacts.AgentRunsStarted([]));

        ActivityEntry Background(ActivityEntry.Stages stage) => ActivityEntry.OfBackground("Review in Background", stage, pr, Account.Login, "r", Now);
    }

    [Fact]
    public void MomentNeedsTwoSecondsAndExpiresAfterFourHours()
    {
        var cards = MakeCards();
        cards.Observed([Event(EventKind.Merged)], Pr(), [], Now);
        Assert.False(cards.TakeMoment(Now, TimeSpan.FromSeconds(1.99)));
        Assert.True(cards.TakeMoment(Now.AddHours(4).AddTicks(-1), TimeSpan.FromSeconds(2)));
        Assert.False(cards.TakeMoment(Now.AddHours(2), TimeSpan.FromSeconds(2)));
        cards.Observed([Event(EventKind.ReviewApproved)], Pr(), [], Now);
        Assert.False(cards.TakeMoment(Now.AddHours(4), TimeSpan.FromSeconds(2)));
    }

    [Fact]
    public void RecordCountsStartsAndKeepsTroubleForOneHour()
    {
        using var folder = new TestFolder();
        var windows = new FakeWindows();
        var clock = new Clock { Now = Now };
        var cards = MakeCards();
        var store = new Store(new StateStore(null), [], new(), StoreFiles.In(folder.Path), new() { Windows = windows, Clock = clock }) { Cards = cards };
        var unsettled = 0;
        cards.Unsettled += () => unsettled++;
        var ok = new ActivityEntry(Now, ActivityEntry.Kinds.Run) { PrID = "PR_1", Ok = true };
        store.Record([ok, ok with { Ok = false }, ok with { Stage = ActivityEntry.Stages.Ready }]);
        Assert.Equal(1, cards.AgentRuns);
        Assert.Equal(1, windows.Counts["agentRuns"]);
        Assert.Equal(2, unsettled);
        Assert.False(cards.IsCalm(store, Now.AddHours(1)));
        Assert.True(cards.IsCalm(store, Now.AddHours(1).AddTicks(1)));
        store.Offline = true;
        Assert.False(cards.IsCalm(store, Now.AddHours(2)));
    }

    [Fact]
    public void ShowCountsOnlyNewUpdatesForTheReceipt()
    {
        using var folder = new TestFolder();
        var windows = new FakeWindows();
        var cards = MakeCards();
        var store = new Store(new StateStore(null), [Account], new(), StoreFiles.In(folder.Path),
            new() { Windows = windows, Clock = new Clock { Now = Now } }) { Cards = cards };
        var pr = Pr();
        store.SetTracked(state => state.Prs = state.Prs.SetItem(pr.Id, pr));
        var update = Event(EventKind.Comment, id: "comment");
        var reminder = Event(EventKind.Reminder, id: "reminder");
        var merge = Event(EventKind.Merged, own: true, id: "merge");
        var quiet = Event(EventKind.CiPassed, own: true, id: "bot") with { Bot = true };
        store.Show([update, reminder, merge, quiet]);
        store.Show([update], snoozedAt: Now);
        store.Show([update], replayed: [update]);
        Assert.Equal(1, cards.UpdatesPinged);
        Assert.Equal(1, cards.UpdatesQuiet);
        Assert.Equal(1, cards.Merged);
        Assert.True(cards.TakeMoment(Now, TimeSpan.FromSeconds(2)));
    }

    private static CardFacts MakeCards()
    {
        Dictionary<string, long?> saved = [];
        return new(key => saved.GetValueOrDefault(key), (key, value) => saved[key] = value);
    }
}
