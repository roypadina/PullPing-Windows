using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using PadinaDesign;
using PadinaKit;
using PullPing.App;

namespace PullPing.Tests;

/// <summary>No window is larger than the free part of its screen, and nothing in it is cut off there.</summary>
public sealed class WindowRoomTests
{
    // Work areas without the taskbar: 1920x1080 at 100, 125, 150 and 200 %, and a small laptop at 100 and 125 %.
    private static readonly (string Name, Rect Room)[] Screens =
    [
        ("100", new(0, 0, 1920, 1032)), ("125", new(0, 0, 1536, 816)), ("150", new(0, 0, 1280, 672)), ("200", new(0, 0, 960, 492)),
        ("laptop", new(0, 0, 1366, 720)), ("laptop-125", new(0, 0, 1092.8, 566.4)),
    ];

    [Fact]
    public async Task EverySettingsPage()
    {
        if (!OperatingSystem.IsWindows()) return;
        await WpfHost.Run(() =>
        {
            var store = Fixtures.SampleStore();
            foreach (var page in SettingsPages.All.Select(x => x.Title))
                OnEveryScreen("settings-" + page.ToLowerInvariant(), () =>
                {
                    store.SettingsPage = page;
                    return new SettingsWindow(store);
                }, window => window.Hide());
        });
    }

    [Fact]
    public async Task TheMainWindowAndTheSheetsWithAHeight()
    {
        if (!OperatingSystem.IsWindows()) return;
        await WpfHost.Run(() =>
        {
            var store = Fixtures.SampleStore();
            OnEveryScreen("main", () => new MainWindow(store), window => ((MainWindow)window).CloseForShutdown());
            OnEveryScreen("add-account", () => new PDWindow("Add Account", AddAccountSheet.Picture(store, new()), 520, 675, resizes: false));
            OnEveryScreen("prompt", () => new PDWindow("Prompt", PromptSheet.Make(store, Enum.GetValues<Scenario>()[0], null, () => { }), PromptSheet.Width, PromptSheet.Height));
        });
    }

    [Fact]
    public async Task WelcomeKeepsTheUsageSwitchAndItsButtonsInView()
    {
        if (!OperatingSystem.IsWindows()) return;
        await WpfHost.Run(() =>
        {
            var store = Fixtures.SampleStore();
            var app = KitApp.From(typeof(KitParts).Assembly, "PullPing", KitParts.Slug, KitParts.Repository, Path.Combine(Path.GetTempPath(), "pullping-no-kit")) with
            {
                FeedbackEndpoint = new("https://relay.invalid/"),
            };
            var usage = new UsageData(app, new KitStore(null), 1, () => new(null, false, false));
            foreach (var (screen, room) in Screens.Append(("175", new Rect(0, 0, 1097, 569))))
            {
                PDScreen.MadeUp = room;
                var window = new WelcomeWindow(store, usage);
                try
                {
                    window.ShowActivated = false;
                    window.Show();
                    for (var i = 0; i < 4; i++) window.UpdateLayout();
                    var outer = (ScrollViewer)window.Content;
                    Assert.True(outer.ScrollableHeight <= 0.5, $"{screen}: the whole window scrolls by {outer.ScrollableHeight}");
                    var parts = Under(window).OfType<FrameworkElement>().Where(part => part is CheckBox or Button &&
                        AutomationProperties.GetName(part) is "Share anonymous usage data" or WelcomeText.Done).ToList();
                    Assert.Equal(2, parts.Count);
                    foreach (var part in parts)
                    {
                        var at = part.TransformToAncestor(outer).TransformBounds(new Rect(part.RenderSize));
                        Assert.True(at.Top >= 0 && at.Bottom <= outer.ActualHeight + 0.5,
                            $"{screen}: {AutomationProperties.GetName(part)} at {at} in {outer.ActualHeight}");
                    }
                }
                finally
                {
                    window.Hide();
                    PDScreen.MadeUp = null;
                }
            }
        });

        static IEnumerable<DependencyObject> Under(DependencyObject root) =>
            Enumerable.Range(0, VisualTreeHelper.GetChildrenCount(root)).Select(i => VisualTreeHelper.GetChild(root, i))
                .SelectMany(Under).Prepend(root);
    }

    /// <summary>Opens it on every screen. At 150 % it is drawn too, as large as it came out there.</summary>
    private static void OnEveryScreen(string name, Func<Window> make, Action<Window>? close = null)
    {
        foreach (var (screen, room) in Screens)
        {
            PDScreen.MadeUp = room;
            try
            {
                var window = make();
                window.ShowActivated = false;
                window.Show();
                var problems = PDScreen.Unreachable(window);
                var (width, height, title) = (window.Width, window.Height, window.Title);
                (close ?? (w => w.Close()))(window);
                Assert.True(problems.Count == 0, $"{name} at {screen}: {string.Join("; ", problems)}");
                if (screen != "150" || window.Content is not FrameworkElement page) continue;
                window.Content = null;
                var folder = Environment.GetEnvironmentVariable("PULLPING_PICTURES") ?? Path.Combine(Path.GetTempPath(), "pullping-pictures");
                Directory.CreateDirectory(folder);
                PDPicture.Save(page, Path.Combine(folder, $"room-150-{name}.png"), width, height, 1.5, title, rounded: true);
            }
            finally { PDScreen.MadeUp = null; }
        }
    }
}
