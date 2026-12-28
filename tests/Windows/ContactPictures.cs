using System.Reflection;
using System.Windows;
using PadinaKit;
using PullPing.App;

namespace PullPing.Tests;

public sealed class ContactPictures
{
    private const BindingFlags Internal = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic;
    private static readonly DateTimeOffset Now = new(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);
    private static readonly KitApp Built = new()
    {
        Name = "PullPing", Slug = KitParts.Slug, Version = "0.18.0", DataFolder = "", Repo = new(KitParts.Repository),
        FeedbackEndpoint = new("https://example.invalid"),
    };

    [Fact]
    public async Task Cards()
    {
        if (!OperatingSystem.IsWindows()) return;
        await WpfHost.Run(() =>
        {
            var receipt = KitParts.Receipt(124, 37, 8, 12, Now.AddDays(-24));
            WpfHost.Save("support-card", () => Card("Support", Built, receipt, (Action<SupportAnswer>)(_ => { }), Now), 390, 0);
            WpfHost.Save("feedback-card", () => Card("Feedback", Built, (Action<FeedbackAnswer>)(_ => { }), 2), 390, 0);
        });
    }

    [Fact]
    public async Task Forms()
    {
        if (!OperatingSystem.IsWindows()) return;
        await WpfHost.Run(() =>
        {
            var store = Fixtures.SampleStore(at: Now);
            foreach (var kind in new[] { FeedbackKind.Bug, FeedbackKind.Feature })
                WpfHost.Save("form-" + kind.ToString().ToLowerInvariant(), () =>
                {
                    var form = new ReportWindow(Built, 1, () => UsageFacts.Diagnostics(store), supporterNote: KitParts.SupporterNote);
                    typeof(ReportWindow).GetField("kind", Internal)!.SetValue(form, kind);
                    return (FrameworkElement)typeof(ReportWindow).GetMethod("Form", Internal)!.Invoke(form, [null, false])!;
                }, 540, 0);
        });
    }

    private static FrameworkElement Card(string method, params object[] args) =>
        (FrameworkElement)typeof(ContactCards).GetMethod(method, Internal)!.Invoke(null, args)!;
}
