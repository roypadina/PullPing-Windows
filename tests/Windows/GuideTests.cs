using System.IO;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using PadinaDesign;
using PadinaKit;
using PullPing.App;

namespace PullPing.Tests;

public sealed class GuideTests(ITestOutputHelper output)
{
    [Fact]
    public void TourCopyMatchesTheMacOrder()
    {
        var source = File.ReadAllText(RepoPaths.Mac("Sources", "PullPing", "GuideContent.swift"));
        var ids = Regex.Matches(source, "GuidePage\\(tour: \"([^\"]+)\"").Select(match => match.Groups[1].Value);
        var tour = GuidePages.Tour;
        Assert.Equal(ids, tour.Select(page => page.Id));
        Assert.Empty(GuidePages.News);
        Assert.Empty(GuideRules.Check(tour, GuidePages.News));

        foreach (var page in tour)
        {
            Assert.True(new Version(page.Introduced) <= typeof(GuidePages).Assembly.GetName().Version, "a page newer than the app says New for ever");
            Assert.Null(page.Updated);
            Assert.Null(page.Changed);
            foreach (var words in new[] { page.Title, page.Text, page.Picture })
            {
                Assert.False(string.IsNullOrWhiteSpace(words), page.Id);
                Assert.DoesNotMatch(new Regex(@"\b(menu bar|Mac|keychain|Dock|System Settings|top right)\b|⌘",
                    RegexOptions.IgnoreCase | RegexOptions.CultureInvariant), words);
            }
        }
    }

    [Theory]
    [MemberData(nameof(GuidePictures.Ids), MemberType = typeof(GuidePictures))]
    public Task TourArtDrawsTwice(string id) => WpfHost.Run(async () =>
    {
        var page = GuidePages.Tour.Single(page => page.Id == id);
        try
        {
            PDLook.Use(false);
            var light = page.Art();
            await Draw(id, light);
            PDLook.Use(true);
            var dark = page.Art();
            Assert.NotSame(light, dark);
            await Draw(id, dark);
        }
        finally { PDLook.Use(false); }
    });

    private async Task Draw(string id, FrameworkElement art)
    {
        Assert.False(art.IsHitTestVisible);
        Assert.False(art.Focusable);
        Assert.Equal(KeyboardNavigationMode.None, KeyboardNavigation.GetTabNavigation(art));
        Assert.Equal(KeyboardNavigationMode.None, KeyboardNavigation.GetControlTabNavigation(art));
        Assert.Equal(KeyboardNavigationMode.None, KeyboardNavigation.GetDirectionalNavigation(art));

        var size = new Size(510, 248);
        var frame = new Border { Width = size.Width, Height = size.Height, Child = art };
        using var source = new HwndSource(new HwndSourceParameters("guide-test")
        {
            Width = (int)size.Width, Height = (int)size.Height, WindowStyle = unchecked((int)0x80000000),
            PositionX = -32000, PositionY = -32000,
        }) { RootVisual = frame };
        frame.Measure(size);
        frame.Arrange(new Rect(size));
        await frame.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);
        frame.UpdateLayout();
        Assert.InRange(art.ActualWidth, 1, size.Width);
        Assert.InRange(art.ActualHeight, 1, size.Height);

        var content = (FrameworkElement)((Viewbox)art).Child;
        var scale = content.TransformToAncestor(art).Transform(new Point(1, 0)).X
            - content.TransformToAncestor(art).Transform(new Point()).X;
        output.WriteLine($"{id} ({(PDLook.Dark ? "dark" : "light")}): {content.ActualWidth:F1} × {content.ActualHeight:F1}, scale {scale:F3}");

        var text = LiveFocus.Descendants(art).OfType<TextBlock>().Where(block => block.IsVisible).ToArray();
        switch (id)
        {
            case "menu-bar":
                AssertReadable("3 of 5 need you");
                AssertReadable("9:41");
                break;
            case "pop-up-style":
                AssertReadable("Island · every case");
                AssertReadable("Hairline · a choice");
                AssertReadable("Capsule · a choice");
                Assert.Equal(8, text.Count(block => block.Text == "Preview"));
                break;
            case "remind-me":
                AssertReadable("Open in Browser");
                AssertReadable("Stop Tracking");
                AssertReadable("Tomorrow at 9:00");
                break;
            case "window":
                var label = AssertReadable("My Pull Requests");
                var natural = new TextBlock { Text = label.Text, FontFamily = label.FontFamily, FontSize = label.FontSize, FontWeight = label.FontWeight };
                natural.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                Assert.True(natural.DesiredSize.Width <= label.ActualWidth + 1, "My Pull Requests is clipped.");
                break;
        }

        TextBlock AssertReadable(string words)
        {
            var block = Assert.Single(text, candidate => candidate.Text == words);
            Assert.True(block.FontSize * scale >= 9, $"{id}: {words} is smaller than 9 px at 96 DPI.");
            return block;
        }

        var bitmap = new RenderTargetBitmap((int)size.Width, (int)size.Height, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(frame);
        var pixels = new byte[bitmap.PixelWidth * bitmap.PixelHeight * 4];
        bitmap.CopyPixels(pixels, bitmap.PixelWidth * 4, 0);
        Assert.Contains(pixels, value => value > 0);
    }
}
