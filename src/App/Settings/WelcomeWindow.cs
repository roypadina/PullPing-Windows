using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using PadinaDesign;
using PadinaKit;

namespace PullPing.App;

internal sealed class WelcomeWindow : PDWindow
{
    internal WelcomeWindow(Store store, UsageData usage) : base(WelcomeText.WindowTitle, new Border(), 440)
    {
        var body = (Border)((ScrollViewer)Content).Content;
        // The window scrolls as a whole when the screen is too low: the part above the switch and buttons gives up that height instead.
        var outer = (ScrollViewer)Content;
        outer.ScrollChanged += (_, _) =>
        {
            if (outer.ScrollableHeight > 0.5 && body.Child is PDSetupSheet sheet && ((Border)sheet.Children[^1]).Child is ScrollViewer words)
                words.MaxHeight = Math.Max(0, words.ActualHeight - outer.ScrollableHeight);
        };
        IsVisibleChanged += (_, e) =>
        {
            if (e.NewValue is true)
                body.Child = Make(store, usage, this, Close);
            else
                usage.AwaitingWelcome = false;
        };
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        e.Cancel = true;
        Hide();
    }

    internal static PDButton TrayButton()
    {
        var button = SettingViews.Button(WelcomeText.TraySettings, () => TraySettings.Open(), WelcomeText.TraySettingsTip);
        button.HorizontalAlignment = HorizontalAlignment.Left;
        return button;
    }

    internal static FrameworkElement Make(Store store, UsageData usage, Window? owner = null, Action? close = null)
    {
        var lines = WelcomeText.Lines.Select(line => PD.Fill(
            PD.V(3, PD.Text(line.Title, PDFont.Title, wrap: true), PD.Text(line.Text, PDFont.Body, PDColor.SecondaryInk, wrap: true),
                line.Glyph == Glyphs.Info ? TrayButton().Margin(0, 5) : null),
            left: new Border { Width = 28, VerticalAlignment = VerticalAlignment.Top, Child = AppIcons.Icon(AppIcons.Of(line.Glyph), 20, PDColor.Accent) }
                .Margin(0, 3, 12))).ToArray();
        var words = PD.V(16, [.. lines,
            new PDGroup("", new PDLine(WelcomeText.Free, WelcomeText.Coffee, new PDButton("Support on Ko-fi ☕", store.Windows.Support, "Open ko-fi.com in the browser", small: true))),
            new PDGroup("", GeneralPage.Startup(store, owner))]).Margin(24, 18, 24, 4);
        var body = new ScrollViewer { Content = words, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false };
        var add = new PDButton(WelcomeText.AddAccount, () =>
        {
            close?.Invoke();
            store.Windows.ShowSettings(SettingsPages.Accounts);
        }, WelcomeText.AddAccountTip) { HorizontalAlignment = HorizontalAlignment.Left };
        var done = new PDButton(WelcomeText.Done, () => close?.Invoke(), WelcomeText.DoneTip, PDButtonKind.Filled).Default();
        var sheet = SettingViews.FormFirst(new PDSetupSheet(WelcomeText.Title, WelcomeText.Intro, body, [done], leading: add,
            sign: new Image { Source = AppIcon.Picture(), Width = 56, Height = 56, VerticalAlignment = VerticalAlignment.Top }));
        ((Border)sheet.Children[^1]).Padding = new Thickness(0);
        // The usage switch stays with the buttons, under what scrolls: whoever can press one has had it on screen.
        if (UsageSettings.WelcomeGroup(usage, $"Settings › {SettingsPages.General} › Usage Data") is { } share)
        {
            var pinned = new Border { Child = share, Padding = new Thickness(24, 12, 24, 0) };
            DockPanel.SetDock(pinned, Dock.Bottom);
            sheet.Children.Insert(sheet.Children.Count - 1, pinned);
            KeyboardNavigation.SetTabNavigation(pinned, KeyboardNavigationMode.Local);
            KeyboardNavigation.SetTabIndex(pinned, 1);
            KeyboardNavigation.SetTabIndex(sheet.Children[1], 2);
        }
        return sheet;
    }
}
