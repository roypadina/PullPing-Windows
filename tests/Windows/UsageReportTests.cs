using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using PadinaKit;
using PadinaDesign;
using PullPing.App;

namespace PullPing.Tests;

public sealed class UsageReportTests
{
    [Fact]
    public Task WelcomeHoldsADueReportUntilHiddenAndKeepsTheOptOut() => WpfHost.Run(async () =>
    {
        using var folder = new TestFolder();
        using var relay = new TcpListener(IPAddress.Loopback, 0);
        relay.Start();
        var app = new KitApp
        {
            Name = "PullPing", Slug = KitParts.Slug, Repo = new(KitParts.Repository), Version = "0.18.0", DataFolder = folder.Path,
            FeedbackEndpoint = new($"http://127.0.0.1:{((IPEndPoint)relay.LocalEndpoint).Port}"),
        };
        var kept = KitStore.For(app);
        using var updater = new Updater(app, kept, new(() => null, _ => Task.CompletedTask, () => { }, action => action(), () => TimeSpan.Zero));
        var store = new Store(new StateStore(null), [], new(), prefs: Prefs.Memory());
        var usage = KitParts.CreateUsage(app, kept, updater, store, preview: false);
        var now = DateTimeOffset.UtcNow;
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(5));
        usage.Start(now.AddDays(-2));
        Assert.True(usage.AwaitingWelcome);
        Assert.False(await usage.SendIfDueAsync(now, null, timeout.Token));
        Assert.False(relay.Pending());

        store.Prefs!.Set(DefaultsKey.DidShowWelcome, true);
        var window = new WelcomeWindow(store, usage);
        window.Show();
        try
        {
            Assert.True(usage.AwaitingWelcome);
            var toggle = Assert.Single(Elements(window).OfType<PDToggle>(), row =>
                Elements(row).OfType<TextBlock>().Any(text => text.Text == "Share anonymous usage data"));
            var box = Assert.Single(Elements(toggle).OfType<CheckBox>());
            Assert.True(box.IsChecked);
            box.IsChecked = false;
            Assert.False(usage.Enabled);
            window.Close();
            Assert.False(window.IsVisible);
            Assert.False(usage.AwaitingWelcome);
            Assert.True(store.Prefs.Flag(DefaultsKey.DidShowWelcome));
            var next = KitParts.CreateUsage(app, KitStore.For(app), updater, store, preview: false);
            Assert.False(next.AwaitingWelcome);
            Assert.False(next.Enabled);
        }
        finally { window.Hide(); }

        static IEnumerable<DependencyObject> Elements(DependencyObject root) =>
            LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>().SelectMany(Elements).Prepend(root);
    });

    [Fact]
    public async Task KitSendsWindowsReportWithoutUserText()
    {
        if (!OperatingSystem.IsWindows()) return;
        using var folder = new TestFolder();
        using var relay = new TcpListener(IPAddress.Loopback, 0);
        relay.Start();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));
        var request = Receive(relay, timeout.Token);

        var start = new DateTimeOffset(2026, 12, 20, 22, 30, 0, TimeSpan.Zero);
        var store = Fixtures.SampleStore(at: start);
        store.Settings = store.Settings with
        {
            NtfyServer = "https://push.example.invalid", NtfyTopic = "fixture-topic", WatchedIssueRepos = ["octo-org/widgets"],
        };
        store.Accounts = [new("fixture-account", label: "Fixture Account", authKind: AuthKind.Oauth)];
        var endpoint = new Uri($"http://127.0.0.1:{((IPEndPoint)relay.LocalEndpoint).Port}");
        var app = new KitApp
        {
            Name = "PullPing", Slug = KitParts.Slug, Repo = new(KitParts.Repository), Version = "0.18.0",
            DataFolder = folder.Path, FeedbackEndpoint = endpoint,
        };
        // No registry fixtures: this app is the only candidate and must exclude itself.
        var usage = new UsageData(app, new KitStore(null), 1, () => new(null, false, false),
            new Dictionary<string, string> { [app.Slug] = KitApps.UninstallKeys[app.Slug] },
            newId: () => Guid.Parse("abcdef00-1234-4567-89ab-1234abcdef00"), appSettings: () => UsageFacts.Settings(store));

        usage.Start(start);
        usage.Count("popupsShown", 4);
        usage.Count("popupOpened");
        usage.Count("popupSnoozed");
        usage.Count("popupMuted");
        usage.Count("popupClosed");
        usage.Count("windowOpened");
        usage.Count("agentRuns", 2);
        var sent = await usage.SendIfDueAsync(start.AddDays(1), start, timeout.Token);
        var payload = await request;
        Assert.True(sent);
        Assert.Equal(payload, usage.LastReport);
        using var parsed = JsonDocument.Parse(payload);
        var report = parsed.RootElement;
        Assert.Equal(new[] { "app", "arch", "build", "counts", "day", "install", "installAge", "lang", "os", "otherApps", "settings", "version" },
            report.EnumerateObject().Select(x => x.Name).Order(StringComparer.Ordinal));
        Assert.Equal("pullping-windows", report.GetProperty("app").GetString());
        Assert.Equal("2026-12-21", report.GetProperty("day").GetString());
        Assert.Equal("ABCDEF00-1234-4567-89AB-1234ABCDEF00", report.GetProperty("install").GetString());
        Assert.Equal("0.18.0", report.GetProperty("version").GetString());
        Assert.Equal("1", report.GetProperty("build").GetString());
        Assert.Equal("1", report.GetProperty("installAge").GetString());
        Assert.Matches(@"\A(10|11)\z", report.GetProperty("os").GetString()!);
        Assert.Matches(@"\A(arm64|x86_64)\z", report.GetProperty("arch").GetString()!);
        Assert.Matches(@"\A([a-z]{2,3}|\?)\z", report.GetProperty("lang").GetString()!);
        Assert.Empty(report.GetProperty("otherApps").EnumerateArray());

        var settings = report.GetProperty("settings").EnumerateObject().ToDictionary(x => x.Name, x => x.Value.GetString()!);
        var expected = UsageFacts.Settings(store).ToDictionary();
        expected.Add("installSource", "direct");
        expected.Add("updateChecks", "none");
        Assert.Equal(expected.OrderBy(x => x.Key), settings.OrderBy(x => x.Key));
        Assert.Equal("true", settings["phoneSelfHosted"]);
        Assert.Equal("true", settings["accountsOAuth"]);
        Assert.Equal(new Dictionary<string, int>
        {
            ["launches"] = 1, ["popupsShown"] = 4, ["popupOpened"] = 1, ["popupSnoozed"] = 1,
            ["popupMuted"] = 1, ["popupClosed"] = 1, ["windowOpened"] = 1, ["agentRuns"] = 2,
        }, report.GetProperty("counts").EnumerateObject().ToDictionary(x => x.Name, x => x.Value.GetInt32()));
        Assert.All(new[] { "fixture-account", "Fixture Account", "octo-org/widgets", "fixture-topic", "push.example.invalid" },
            value => Assert.DoesNotContain(value, payload));
        usage.Stop();
    }

    [Fact]
    public async Task WaitingOptOutIsAppliedBeforeTheFirstReport()
    {
        using var folder = new TestFolder();
        using var relay = new TcpListener(IPAddress.Loopback, 0);
        relay.Start();
        var now = new DateTimeOffset(2026, 12, 28, 10, 0, 0, TimeSpan.Zero);
        var places = StoreFiles.In(folder.Path);
        var store = new Store(new StateStore(null), [], new(), places);
        var app = new KitApp
        {
            Name = "PullPing", Slug = KitParts.Slug, Repo = new(KitParts.Repository), Version = "0.18.0",
            DataFolder = folder.Path, FeedbackEndpoint = new($"http://127.0.0.1:{((IPEndPoint)relay.LocalEndpoint).Port}"),
        };
        var kept = KitStore.For(app);
        var usage = new UsageData(app, kept, 1, () => new(null, false, false));
        usage.Start(now.AddDays(-2));
        usage.Stop();
        new StateRequest(StateRequest.Actions.KitSettings, "", now, Switches: ValueMap.Of((KitSettings.Usage, false))).Enqueue(places.Requests);

        store.TakeSettingsRequests();
        Assert.Single(StateRequest.Pending(places.Requests));
        using var updater = new Updater(app, kept, new(() => null, _ => Task.CompletedTask, () => { }, action => action(), () => TimeSpan.Zero));
        store.SupportsKitSetting = key => key == KitSettings.Usage;
        store.SaveKitReceipts = _ => true;
        store.ApplyKitSettings = switches => KitParts.ApplySettings(app, kept, updater, usage, switches);
        Assert.True(store.TakeSettingsRequests());
        usage.Start(now);
        Assert.False(await usage.SendIfDueAsync(now, null, TestContext.Current.CancellationToken));
        Assert.False(relay.Pending());
        Assert.False(usage.Enabled);
        Assert.Empty(StateRequest.Pending(places.Requests));
        Assert.True(KitSettings.Saved(KitSettings.Usage, false, KitSettings.Read(folder.Path)));
    }

    [Fact]
    public void ARequestThatCannotBeDeletedDoesNotReplayAfterRestart()
    {
        using var folder = new TestFolder();
        var places = StoreFiles.In(folder.Path);
        var request = new StateRequest(StateRequest.Actions.KitSettings, "", DateTimeOffset.UtcNow,
            Switches: ValueMap.Of((KitSettings.Usage, true)));
        var path = request.Enqueue(places.Requests);
        var applications = 0;
        var kept = new KitStore(folder["kit.json"]);
        Store Start(KitStore kit) => new(new StateStore(null), [], new(), places)
        {
            KitReceipts = kit.Node(KitSettings.Applied) as System.Text.Json.Nodes.JsonObject ?? [],
            SupportsKitSetting = _ => true,
            ApplyKitSettings = _ => applications++,
            SaveKitReceipts = receipts =>
            {
                kit.Set(KitSettings.Applied, receipts.DeepClone());
                return System.Text.Json.Nodes.JsonNode.DeepEquals(KitSettings.Read(folder.Path)?[KitSettings.Applied], receipts);
            },
        };
        var store = Start(kept);
        using (File.Open(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            Assert.False(store.TakeSettingsRequests());
            Assert.Equal(0, applications);
        }
        using (File.Open(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
        {
            Assert.True(store.TakeSettingsRequests());
            Assert.True(File.Exists(path));
            Assert.True(store.TakeSettingsRequests());
            store = Start(new KitStore(folder["kit.json"]));
            Assert.True(store.TakeSettingsRequests());
            Assert.Equal(1, applications);
        }
        Assert.True(store.TakeSettingsRequests());
        Assert.False(File.Exists(path));
    }

    [Fact]
    public async Task OptOutCancelsAReportWaitingForAResponse()
    {
        using var folder = new TestFolder();
        using var relay = new TcpListener(IPAddress.Loopback, 0);
        relay.Start();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));
        var now = new DateTimeOffset(2026, 12, 28, 10, 0, 0, TimeSpan.Zero);
        var app = new KitApp
        {
            Name = "PullPing", Slug = KitParts.Slug, Repo = new(KitParts.Repository), Version = "0.18.0",
            DataFolder = folder.Path, FeedbackEndpoint = new($"http://127.0.0.1:{((IPEndPoint)relay.LocalEndpoint).Port}"),
        };
        var kept = KitStore.For(app);
        using var updater = new Updater(app, kept, new(() => null, _ => Task.CompletedTask, () => { }, action => action(), () => TimeSpan.Zero));
        var usage = new UsageData(app, kept, 1, () => updater.ForUsageData);
        usage.Start(now.AddDays(-2));
        var sending = usage.SendIfDueAsync(now, null, timeout.Token);
        using var connection = await relay.AcceptTcpClientAsync(timeout.Token);
        using var reader = new StreamReader(connection.GetStream());
        Assert.Equal("POST /v1/events HTTP/1.1", await reader.ReadLineAsync(timeout.Token));
        Assert.True(KitParts.ApplySettings(app, kept, updater, usage, ValueMap.Of((KitSettings.Usage, false))));
        Assert.False(await sending.WaitAsync(TimeSpan.FromSeconds(3), TestContext.Current.CancellationToken));
        Assert.False(await usage.SendIfDueAsync(now.AddDays(2), null, timeout.Token));
        Assert.False(relay.Pending());
    }

    private static async Task<string> Receive(TcpListener relay, CancellationToken token)
    {
        using var connection = await relay.AcceptTcpClientAsync(token);
        using var stream = connection.GetStream();
        using var reader = new StreamReader(stream, Encoding.UTF8, leaveOpen: true);
        Assert.Equal("POST /v1/events HTTP/1.1", await reader.ReadLineAsync(token));
        var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        while (await reader.ReadLineAsync(token) is { Length: > 0 } line)
        {
            var split = line.IndexOf(':');
            headers.Add(line[..split], line[(split + 1)..].Trim());
        }
        Assert.Equal("pullping-windows", headers["User-Agent"]);
        Assert.Equal("en", headers["Accept-Language"]);
        Assert.StartsWith("application/json", headers["Content-Type"]);
        var size = int.Parse(headers["Content-Length"], System.Globalization.CultureInfo.InvariantCulture);
        Assert.InRange(size, 1, 8000);
        // The report has only ASCII fields, so the byte length is also the character length.
        var body = new char[size];
        Assert.Equal(size, await reader.ReadBlockAsync(body, token));
        await stream.WriteAsync("HTTP/1.1 204 No Content\r\nConnection: close\r\n\r\n"u8.ToArray(), token);
        return new(body);
    }

    [Fact]
    public void KitUsesTheMacCardThresholds()
    {
        var now = DateTimeOffset.UtcNow;
        var feedback = new FeedbackPromptState();
        var support = new SupportPromptState();
        CardMoment At(int uses) => new(now, now.AddDays(-7), "0.18.0", uses, uses, Calm: true)
        {
            FeedbackMinUses = CardFacts.FeedbackMinUses, SupportUsesNeeded = CardFacts.SupportUsesNeeded,
        };
        Assert.Equal(ContactCard.None, At(9).Choose(feedback, support));
        Assert.Equal(ContactCard.Feedback, At(10).Choose(feedback, support));
        feedback.Record(FeedbackAnswer.Never, now);
        Assert.Equal(ContactCard.None, At(50).Choose(feedback, support));
        Assert.Equal(ContactCard.Support, At(51).Choose(feedback, support));
    }
}
