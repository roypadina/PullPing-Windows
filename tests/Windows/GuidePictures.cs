using System.Reflection;
using System.Windows;
using PadinaKit;
using PullPing.App;

namespace PullPing.Tests;

public sealed class GuidePictures
{
    public static TheoryData<string> Ids => new(GuidePages.Tour.Select(page => page.Id));

    [Theory]
    [MemberData(nameof(Ids))]
    public Task Page(string id) => WpfHost.Run(() => WpfHost.Save("guide-" + id, () => View(id), 560, 560));

    // The kit exposes the guide through a window. Use that window's content for the offscreen pictures.
    private static FrameworkElement View(string id)
    {
        var pages = GuidePages.Tour;
        var kit = typeof(Guide).Assembly;
        var label = kit.GetType("PadinaKit.GuideLabel", throwOnError: true)!;
        var labels = Array.CreateInstance(label, pages.Count);
        for (var i = 0; i < pages.Count; i++)
            labels.SetValue(Activator.CreateInstance(label, Any, null, [null, null], null), i);
        return (FrameworkElement)Activator.CreateInstance(kit.GetType("PadinaKit.GuideView", throwOnError: true)!, Any, null,
            ["PullPing", pages, labels, pages.ToList().FindIndex(page => page.Id == id), false, (Action)(() => { }), (Action<string>)(_ => { })], null)!;
    }

    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
}
