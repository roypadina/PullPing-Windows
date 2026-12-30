using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using PadinaDesign;
using PadinaKit;

namespace PullPing.App;

internal sealed class WelcomeWindow : PDWindow
{
    internal WelcomeWindow(Store store, UsageData usage) : base(WelcomeText.WindowTitle, new Border(), 440)
    {
        var body = (Border)((ScrollViewer)Content).Content;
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
        var body = PD.V(16, [.. lines, new PDGroup("", GeneralPage.Startup(store, owner)),
            UsageSettings.WelcomeGroup(usage, $"Settings › {SettingsPages.General} › Usage Data"),
            new PDGroup("", new PDLine(WelcomeText.Free, WelcomeText.Coffee, new PDButton("Support on Ko-fi ☕", store.Windows.Support, "Open ko-fi.com in the browser", small: true)))]);
        var add = new PDButton(WelcomeText.AddAccount, () =>
        {
            close?.Invoke();
            store.Windows.ShowSettings(SettingsPages.Accounts);
        }, WelcomeText.AddAccountTip) { HorizontalAlignment = HorizontalAlignment.Left };
        var done = new PDButton(WelcomeText.Done, () => close?.Invoke(), WelcomeText.DoneTip, PDButtonKind.Filled).Default();
        return SettingViews.FormFirst(new PDSetupSheet(WelcomeText.Title, WelcomeText.Intro, body, [done], leading: add,
            sign: new Image { Source = AppIcon.Picture(), Width = 56, Height = 56, VerticalAlignment = VerticalAlignment.Top }));
    }
}
