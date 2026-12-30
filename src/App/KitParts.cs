using System.Diagnostics;
using System.Globalization;
using System.Text.Json.Nodes;
using System.IO;
using System.Windows;
using System.Windows.Threading;
using PadinaDesign;
using PadinaKit;

namespace PullPing.App;

/// <summary>Updates, guide, reports, cards and usage data: the shared kit's parts, joined to this app. One per <see cref="AppHost"/>, on the window's thread.</summary>
internal sealed class KitParts : IDisposable
{
    internal const string Slug = "pullping-windows", Repository = "https://github.com/roypadina/PullPing-Windows";
    internal const string SupporterNote = "Tipped on Ko-fi? Add your Ko-fi name and your request goes to the front of my queue.";
    internal const string PathKey = "pathFolder";
    private const string InstalledKey = "installedAt", VersionKey = "lastVersion";
    // The version alone tells two releases apart; the relay wants a number beside it.
    private const int Build = 1;

    private readonly AppHost host;
    private readonly Store store;
    private readonly KitStore kept;
    private readonly UpdateWindow updateWindow;
    private readonly DispatcherTimer quarter = new() { Interval = TimeSpan.FromMinutes(15) };
    private readonly DispatcherTimer calm = new() { Interval = TimeSpan.FromSeconds(10) };
    private readonly CardFacts facts;
    private bool begun;
    private DateTimeOffset? plannedCard;

    private static KitApp Made() => KitApp.From(typeof(KitParts).Assembly, Program.Name, Slug, Repository, AppHome.Folder);
    /// <summary>What the kit remembers; also for `--cleanup`, which runs without the rest.</summary>
    internal static KitStore Kept() => KitStore.For(Made());

    /// <param name="preview">The demo: nothing is remembered.</param>
    internal KitParts(Application app, AppHost host, Store store, bool preview)
    {
        (this.host, this.store) = (host, store);
        App = Made();
        kept = preview ? new KitStore(null) : KitStore.For(App);
        if (!preview) FileWindow.Start(kept);
        // Quit stops the store, which saves everything: until then nothing has to be finished.
        Updater = new(App, kept, UpdateWindow.Host(app, () => host.BusyWith ?? Cards?.Report.BusyWith, _ => Task.CompletedTask, host.Quit));
        updateWindow = new(Updater);
        Usage = CreateUsage(App, kept, Updater, store, preview);
        Guide = new(App, kept, new(GuidePages.Tour, GuidePages.News, () => host.IsBusyForGuide));
        Guide.OpenedByUser += news => Usage.Count(news ? UsageCounter.WhatsNewOpened : UsageCounter.GuideOpened);
        Cards = new(App, kept, Usage, new(AboutText.KoFi.Text), Build, () => UsageFacts.Diagnostics(store), supporterNote: SupporterNote);
        if (!preview) Cards.Report.KeepDraft();
        facts = new(kept.Number, (key, value) =>
        {
            if (value is { } number) kept.Set(key, number);
            else kept.Remove(key);
        });
        if (store.Persist) store.Cards = facts;
        facts.Unsettled += CancelCard;
        calm.Tick += (_, _) => TryCard();
        quarter.Tick += (_, _) => SendUsage();
    }

    internal static UsageData CreateUsage(KitApp app, KitStore kept, Updater updater, Store store, bool preview) =>
        new(app, kept, Build, () => updater.ForUsageData, KitApps.UninstallKeys, appSettings: () => UsageFacts.Settings(store))
        {
            AwaitingWelcome = !preview && store.Prefs?.Flag(DefaultsKey.DidShowWelcome) is not true
        };

    internal KitApp App { get; }
    internal Updater Updater { get; }
    internal UsageData Usage { get; }
    internal Guide Guide { get; }
    internal ContactCards Cards { get; }

    /// <param name="outcome">What the setup said about the update it just did.</param>
    /// <param name="ranBefore">This PC had the app before: What's New is for it, the tour is not.</param>
    /// <param name="silent">Windows or an update in the background started the app: nothing opens.</param>
    internal async Task Begin(UpdateOutcome? outcome, bool ranBefore, bool silent)
    {
        begun = true;
        var now = DateTimeOffset.UtcNow;
        if (kept.Date(InstalledKey) is null) kept.Set(InstalledKey, now);
        // The setup's news first: a version that failed must not install itself again.
        if (outcome is not null) await Updater.ApplyOutcome(outcome);
        if (host.IsEnding) return;
        store.KitReceipts = kept.Node(KitSettings.Applied) as JsonObject ?? [];
        store.SupportsKitSetting = key => KitSettings.Keys.Contains(key) && (key == KitSettings.Usage ? Usage.HasEndpoint : App.CanUpdate);
        store.ApplyKitSettings = switches => ApplySettings(App, kept, Updater, Usage, switches);
        store.SaveKitReceipts = receipts =>
        {
            var saved = KitSettings.Read(App.DataFolder);
            if (saved is not null && JsonNode.DeepEquals(saved[KitSettings.Applied], receipts)) return true;
            kept.Set(KitSettings.Applied, receipts.DeepClone());
            return JsonNode.DeepEquals(KitSettings.Read(App.DataFolder)?[KitSettings.Applied], receipts);
        };
        var wait = Stopwatch.StartNew();
        while (!store.TakeSettingsRequests() && wait.Elapsed < TimeSpan.FromSeconds(5))
        {
            await Task.Delay(50);
            if (host.IsEnding) return;
        }
        if (kept.Flag(KitSettings.Ready) != true) kept.Set(KitSettings.Ready, true);
        Updater.Start();
        Guide.Start(ranBefore, silent);
        SendUsage();
        quarter.Start();
    }

    internal static bool ApplySettings(KitApp app, KitStore kept, Updater updater, UsageData usage, ValueMap<string, bool> switches)
    {
        bool Supports(string key) => key == KitSettings.Usage ? usage.HasEndpoint : app.CanUpdate;
        var wanted = KitSettings.Keys.Where(key => switches.ContainsKey(key) && Supports(key))
            .Select(key => (Key: key, Value: switches[key])).ToArray();
        if (wanted.Length == 0) return true;
        foreach (var (key, on) in wanted)
            switch (key)
            {
                case KitSettings.Usage: usage.Enabled = on; break;
                case KitSettings.Checks: updater.CheckAutomatically = on; break;
                case KitSettings.Install: updater.InstallAutomatically = on; break;
            }

        // Kit setters change memory even if the save fails. An equal Usage.Enabled setter does not
        // save again, so retry the kit's write when the file still doesn't hold the choices.
        var saved = KitSettings.Read(app.DataFolder);
        if (wanted.All(x => KitSettings.Saved(x.Key, x.Value, saved))) return true;
        kept.Set(KitSettings.Ready, true);
        saved = KitSettings.Read(app.DataFolder);
        return wanted.All(x => KitSettings.Saved(x.Key, x.Value, saved));
    }

    /// <summary>After another version ran here last: the setup, or a way back.</summary>
    internal bool VersionChanged(bool ranBefore)
    {
        var last = kept.Text(VersionKey);
        if (last == App.Version) return false;
        kept.Set(VersionKey, App.Version);
        return ranBefore || last is not null;
    }

    /// <summary>Once per folder, so that a user who takes `pullping` out of PATH is not overruled at the next start.</summary>
    internal void AddToPath()
    {
        if (UserPath.Tools is not { } tools || kept.Text(PathKey) == tools) return;
        UserPath.Add(tools);
        kept.Set(PathKey, tools);
    }

    /// <summary>For `--install-update`: CI proves a real update with it.</summary>
    internal async void InstallUpdate()
    {
        await Updater.CheckNow();
        if (!host.IsEnding) await Updater.Install();
    }

    /// <summary>A window of ours opens, or something needs the user: no card now.</summary>
    internal void MakeWay()
    {
        CancelCard();
        Cards.Close();
    }

    /// <summary>After a calm look at the tray panel, give this merge or approval one try.</summary>
    internal void PanelClosed(TimeSpan open)
    {
        CancelCard();
        if (!begun || host.IsEnding || host.IsLocked) return;
        var now = store.Clock.Now;
        if (!facts.TakeMoment(now, open) || !facts.IsCalm(store, now)) return;
        plannedCard = now;
        calm.Start();
    }

    private void CancelCard()
    {
        calm.Stop();
        plannedCard = null;
    }

    private void TryCard()
    {
        var now = store.Clock.Now;
        var age = now - plannedCard;
        CancelCard();
        if (host.IsEnding || host.IsLocked || age is null || age < TimeSpan.Zero || age >= TimeSpan.FromSeconds(30)) return;

        var since = kept.Date(InstalledKey);
        Cards.MaybeShow(new(now, since, App.Version, facts.UpdatesPinged, facts.UpdatesPinged,
            Calm: facts.IsCalm(store, now) && DesktopQuiet.Read().Settled)
        {
            CardShowing = host.IsBusyForCard || Guide.IsShowing || Guide.QuietForSupport(now),
            FeedbackMinUses = CardFacts.FeedbackMinUses,
            SupportUsesNeeded = CardFacts.SupportUsesNeeded,
        }, () => Receipt(facts.UpdatesPinged, facts.UpdatesQuiet, facts.Merged, facts.AgentRuns, since ?? now),
            Environment.ProcessPath is { } program ? File.GetLastWriteTimeUtc(program) : null);
    }

    internal static SupportReceipt Receipt(int updates, int quiet, int merged, int runs, DateTimeOffset since)
    {
        var culture = CultureInfo.CurrentCulture;
        var pattern = culture.DateTimeFormat.MonthDayPattern.Replace("MMMM", "MMM", StringComparison.Ordinal);
        var date = since.ToLocalTime().ToString(pattern, culture);
        var count = updates.ToString("N0", culture);
        List<(string Label, string Value)> lines = [];
        void Add(string label, int value) { if (value > 0) lines.Add((label, value.ToString("N0", culture))); }
        Add("Updates pinged", updates);
        Add("Agent runs started", runs);
        Add("Kept quiet", quiet);
        Add("Tracked PRs merged", merged);
        lines.Add(("Price paid", "$0.00"));
        return new($"{count} updates pinged since {date}.\nOnly when it was your turn. 🎯", lines,
            "PullPing is free, open source and made by one person. Tip the human behind the ping?",
            "I only ask after your pull request is merged or approved —\nat most 3× a year for a tip.");
    }

    internal void Report(FeedbackKind kind)
    {
        MakeWay();
        Cards.Report.Show(kind);
    }

    internal void Support()
    {
        MakeWay();
        Cards.OpenTip();
    }

    private void SendUsage()
    {
        var ready = store.TakeSettingsRequests();
        quarter.Interval = ready ? TimeSpan.FromMinutes(15) : TimeSpan.FromSeconds(1);
        if (!ready) return;
        var now = DateTimeOffset.UtcNow;
        Usage.Start(now);
        _ = Usage.SendIfDueAsync(now, kept.Date(InstalledKey));
    }

    public void Dispose()
    {
        store.ApplyKitSettings = null;
        quarter.Stop();
        CancelCard();
        facts.Unsettled -= CancelCard;
        if (store.Cards == facts) store.Cards = null;
        if (begun) Cards.Close();
        Guide.Dispose();
        updateWindow.Dispose();
        Updater.Dispose();
        Usage.Stop();
    }
}
