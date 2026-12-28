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

public sealed class GuideTests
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
            Assert.Equal("1.0", page.Introduced);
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

    [Fact]
    public Task TourArtDrawsTwice() => WpfHost.Run(async () =>
    {
        try
        {
            foreach (var page in GuidePages.Tour)
            {
                PDLook.Use(false);
                var light = page.Art();
                await Draw(light);
                PDLook.Use(true);
                var dark = page.Art();
                Assert.NotSame(light, dark);
                await Draw(dark);
            }
        }
        finally { PDLook.Use(false); }
    });

    private static async Task Draw(FrameworkElement art)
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

        var bitmap = new RenderTargetBitmap((int)size.Width, (int)size.Height, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(frame);
        var pixels = new byte[bitmap.PixelWidth * bitmap.PixelHeight * 4];
        bitmap.CopyPixels(pixels, bitmap.PixelWidth * 4, 0);
        Assert.Contains(pixels, value => value > 0);
    }
}
