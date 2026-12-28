namespace PullPing;

/// <summary>The work behind the receipt and the most recent event that could make a good moment for it.</summary>
internal sealed class CardFacts(Func<string, long?> read, Action<string, long?> write)
{
    internal const int FeedbackMinUses = 10, SupportUsesNeeded = 50;
    private const string UpdatesKey = "supportUpdatesPinged", QuietKey = "supportUpdatesQuiet",
        MergedKey = "supportPRsMerged", RunsKey = "supportAgentRuns",
        SuccessKey = "supportSuccessAt", TroubleKey = "supportTroubleAt";

    private static readonly ValueSet<NeedReason> Trouble = [NeedReason.ChangesRequested, NeedReason.CiFailed, NeedReason.Conflicts];
    private static readonly ValueSet<NeedReason> Weighs = Trouble.Add(NeedReason.ToReview).Add(NeedReason.ReReview).Add(NeedReason.Reminder);
    private static readonly UpdateRules NoUpdates = new(kinds: []);

    internal enum Moments { Success, Stress }

    internal int UpdatesPinged => Number(UpdatesKey);
    internal int UpdatesQuiet => Number(QuietKey);
    internal int Merged => Number(MergedKey);
    internal int AgentRuns => Number(RunsKey);

    internal event Action? Unsettled;

    internal void Observed(IEnumerable<PREvent> events, TrackedPR pr, IEnumerable<PREvent> pinged, DateTimeOffset now)
    {
        var fresh = events.Where(x => x.Seeded != true).ToList();
        var shown = pinged.Count(x => x.Seeded != true && x.Kind is not (EventKind.Reminder or EventKind.ReviewReminder));
        Add(UpdatesKey, shown);
        Add(QuietKey, KeptQuiet(fresh, pr, pinged));
        Add(MergedKey, fresh.Any(x => x.Kind == EventKind.Merged) ? 1 : 0);
        foreach (var item in fresh)
        {
            switch (Moment(item, pr))
            {
                case Moments.Success: write(SuccessKey, now.UtcTicks); break;
                case Moments.Stress: Stressed(now); break;
            }
        }
    }

    internal static void Recorded(Store store, IReadOnlyList<ActivityEntry> entries)
    {
        var cards = store.Cards;
        if (entries.Any(x => x.Ok == false)) cards?.Stressed(store.Clock.Now);
        var runs = AgentRunsStarted(entries);
        if (runs == 0) return;
        cards?.Add(RunsKey, runs);
        cards?.Unsettled?.Invoke();
        store.Windows.Count("agentRuns", runs);
    }

    /// <summary>A long-enough look within four hours uses up this merge or approval's try, even when the store is busy.</summary>
    internal bool TakeMoment(DateTimeOffset now, TimeSpan open)
    {
        if (open < TimeSpan.FromSeconds(2) || Age(SuccessKey, now) is not { } age ||
            age < TimeSpan.Zero || age >= TimeSpan.FromHours(4)) return false;
        write(SuccessKey, null);
        return true;
    }

    internal bool IsCalm(Store store, DateTimeOffset now) =>
        !store.HasError && !store.Offline && !store.Syncing && !store.Settings.IsPaused(now) && store.FirstSync.Count == 0 &&
        !(Age(TroubleKey, now) <= TimeSpan.FromHours(1)) && Calm(store.Prs);

    private void Stressed(DateTimeOffset now)
    {
        write(TroubleKey, now.UtcTicks);
        Unsettled?.Invoke();
    }

    private TimeSpan? Age(string key, DateTimeOffset now) => read(key) is >= 0 and var ticks && ticks <= DateTimeOffset.MaxValue.Ticks
        ? TimeSpan.FromTicks(now.UtcTicks - ticks) : null;

    private int Number(string key) => (int)Math.Clamp(read(key) ?? 0, 0, int.MaxValue);
    private void Add(string key, int by) { if (by > 0) write(key, Math.Min((long)Number(key) + by, int.MaxValue)); }

    internal static Moments? Moment(PREvent e, TrackedPR pr)
    {
        if (e.Seeded == true || !pr.IsPullRequest || !pr.Roles.Contains(Role.Author)) return null;
        if (e.Kind == EventKind.Merged || e.Kind == EventKind.ReviewApproved && !e.IsOwn) return Moments.Success;
        return Notify.Reason(e, pr, NoUpdates) is { } reason && Trouble.Contains(reason) ? Moments.Stress : null;
    }

    internal static int KeptQuiet(IEnumerable<PREvent> events, TrackedPR pr, IEnumerable<PREvent> pinged)
    {
        var shown = pinged.Select(x => x.Id).ToHashSet(StringComparer.Ordinal);
        return events.Count(e => (!e.IsOwn || e.Bot == true) && e.Seeded != true &&
            Notify.Reason(e, pr, NoUpdates) is null && !shown.Contains(e.Id));
    }

    internal static int AgentRunsStarted(IEnumerable<ActivityEntry> entries) =>
        entries.Count(x => x.Kind == ActivityEntry.Kinds.Run && x.Ok == true && x.PrID is not null &&
            x.Stage is null or ActivityEntry.Stages.Started);

    internal static bool Calm(IEnumerable<TrackedPR> prs) => prs.All(x => Attention.NeedReasonOf(x, Weighs) is null);
}

internal sealed partial class Store
{
    internal CardFacts? Cards { get; set; }
}
