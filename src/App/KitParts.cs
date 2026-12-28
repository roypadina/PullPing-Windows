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
    private bool begun;

    private static KitApp Made() => KitApp.From(typeof(KitParts).Assembly, Program.Name, Slug, Repository, AppHome.Folder);
    /// <summary>What the kit remembers; also for `--cleanup`, which runs without the rest.</summary>
    internal static KitStore Kept() => KitStore.For(Made());

    /// <param name="preview">The demo: nothing is remembered.</param>
    internal KitParts(Application app, AppHost host, Store store, bool preview)
    {
        (this.host, this.store) = (host, store);
        App = Made();
        kept = preview ? new KitStore(null) : KitStore.For(App);
        // Quit stops the store, which saves everything: until then nothing has to be finished.
        Updater = new(App, kept, UpdateWindow.Host(app, () => host.BusyWith, _ => Task.CompletedTask, host.Quit));
        updateWindow = new(Updater);
        Usage = new(App, kept, Build, () => Updater.ForUsageData, KitApps.UninstallKeys, appSettings: () => UsageFacts.Settings(store));
        Guide = new(App, kept, new(GuidePages.Tour, GuidePages.News, () => host.IsBusyForGuide));
        Guide.OpenedByUser += news => Usage.Count(news ? UsageCounter.WhatsNewOpened : UsageCounter.GuideOpened);
        Cards = new(App, kept, Usage, new(AboutText.KoFi.Text), Build, () => UsageFacts.Diagnostics(store), supporterNote: SupporterNote);
        quarter.Tick += (_, _) => SendUsage();
    }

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
        Updater.Start();
        Usage.Start(now);
        Guide.Start(ranBefore, silent);
        SendUsage();
        quarter.Start();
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
    internal void MakeWay() => Cards.Close();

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

    private void SendUsage() => _ = Usage.SendIfDueAsync(DateTimeOffset.UtcNow, kept.Date(InstalledKey));

    public void Dispose()
    {
        quarter.Stop();
        if (begun) Cards.Close();
        Guide.Dispose();
        updateWindow.Dispose();
        Updater.Dispose();
        Usage.Stop();
    }
}
