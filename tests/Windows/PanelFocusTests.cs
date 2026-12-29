using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using PadinaDesign;
using PullPing.App;

namespace PullPing.Tests;

/// <summary>Where the keys are when the panel opens. Windows draws the frame only after a key was pressed, so it was easy to miss.</summary>
public sealed class PanelFocusTests
{
    [Fact]
    public async Task WithoutCardsTheKeysAreOnTheButtonAndNothingFramesTheEmptyList()
    {
        if (!OperatingSystem.IsWindows()) return;
        await WpfHost.Run(async () =>
        {
            PDLook.Use(false);
            var always = typeof(KeyboardNavigation).GetProperty("AlwaysShowFocusVisual", BindingFlags.Static | BindingFlags.NonPublic)!;
            var before = always.GetValue(null);
            always.SetValue(null, true);  // as after a key
            var view = new StatusPanelView(new Store(new StateStore(null), [], new AppSettings()));
            var window = new Window { Content = view, Width = 446, Height = 719, ShowInTaskbar = false };
            try
            {
                window.Show();
                await Task.Delay(300);
                view.FocusFirst();
                await Task.Delay(100);
                Assert.Null(List(view).FocusVisualStyle);
                var button = Assert.IsType<PDButton>(FocusManager.GetFocusedElement(window));
                Assert.Equal("Add Account…", AutomationProperties.GetName(button));
                Picture(window, "panel-no-accounts-keys-light");
            }
            finally
            {
                always.SetValue(null, before);
                window.Close();
            }
        });
    }

    [Fact]
    public async Task AListWithCardsStillShowsWhereTheKeysAre()
    {
        if (!OperatingSystem.IsWindows()) return;
        await WpfHost.Run(async () =>
        {
            var window = new Window { Content = new StatusPanelView(Fixtures.SampleStore()), Width = 446, Height = 719, ShowInTaskbar = false };
            window.Show();
            await Task.Delay(300);
            Assert.NotNull(List((StatusPanelView)window.Content).FocusVisualStyle);
            window.Close();
        });
    }

    private static ListBox List(StatusPanelView view) =>
        LiveFocus.Descendants(view).OfType<ListBox>().Single(list => AutomationProperties.GetName(list) == "Pull requests");

    // With the frame, which PDPicture does not know: it belongs to the window.
    private static void Picture(Window window, string name)
    {
        var folder = Environment.GetEnvironmentVariable("PULLPING_PICTURES") ?? Path.Combine(Path.GetTempPath(), "pullping-pictures");
        Directory.CreateDirectory(folder);
        var root = (FrameworkElement)VisualTreeHelper.GetChild(window, 0);
        var picture = new RenderTargetBitmap((int)(root.ActualWidth * 1.5), (int)(root.ActualHeight * 1.5), 144, 144, PixelFormats.Pbgra32);
        picture.Render(root);
        var png = new PngBitmapEncoder { Frames = { BitmapFrame.Create(picture) } };
        using var file = File.Create(Path.Combine(folder, name + ".png"));
        png.Save(file);
    }
}
