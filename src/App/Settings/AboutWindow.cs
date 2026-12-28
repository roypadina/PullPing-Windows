using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using PadinaDesign;
using PadinaKit;

namespace PullPing.App;

internal sealed class AboutWindow : PDWindow
{
    internal AboutWindow(Store store, KitParts kit) : base(AboutText.WindowTitle, Make(store, kit.Updater, kit.Usage.HasEndpoint), 380) { }

    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        e.Cancel = true;
        Hide();
    }

    internal static FrameworkElement Make(Store store, Updater updater, bool sendsReports = true)
    {
        FrameworkElement Center(string text, PDFont font, string ink = PDColor.Ink)
        {
            var words = PD.Text(text, font, ink, wrap: true);
            words.TextAlignment = TextAlignment.Center;
            return words;
        }

        PDButton Button(string label, Action act, string tip, PDButtonKind kind = PDButtonKind.Quiet) => new(label, act, tip, kind, small: true);
        PDButton Link(string label, Url url, string tip, PDButtonKind kind = PDButtonKind.Quiet) => Button(label, () => store.Windows.Open(url), tip, kind);
        var windows = store.Windows;
        var reportTip = sendsReports ? "No GitHub account needed" : "Opens the form on GitHub";

        return PD.V(12,
            new Image { Source = AppIcon.Picture(), Width = 96, Height = 96, HorizontalAlignment = HorizontalAlignment.Center },
            PD.V(2, Center(AboutText.Name, PDFont.Sentence).Heading(1), Center($"Version {AboutText.Version} · Beta", PDFont.Meta, PDColor.SecondaryInk),
                Centered(UpdateButton(updater)).Margin(0, 4, 0, 0)),
            PD.V(6, Center(AboutText.MadeBy, PDFont.Title), Center(AboutText.Story, PDFont.Body), Center(AboutText.Coffee, PDFont.Body)),
            Centered(new PDFlow(8, Button("Support on Ko-fi ☕", windows.Support, "Open ko-fi.com in the browser", PDButtonKind.Filled),
                Link("GitHub", AboutText.GitHub, "Open the source code in the browser")).Margin(0, 2)),
            Centered(new PDFlow(8, Button("PullPing Guide", () => windows.GuideEntries[0].Run!.Run(), AboutText.GuideTip),
                Link("Release Notes", AboutText.Releases, "Open the Releases page on GitHub"))),
            PD.Hairline(),
            PD.V(6, Center(AboutText.HelpTitle, PDFont.Title), Center(AboutText.HelpText, PDFont.Meta, PDColor.SecondaryInk)),
            Centered(new PDFlow(8, Button("Report a Bug…", windows.ReportBug, reportTip),
                Button("Request a Feature…", windows.RequestFeature, reportTip))),
            Centered(Link("Contribute", AboutText.Contribute, "How to help, on GitHub")),
            Centered(Link(AboutText.Copyright, AboutText.License, "Read the MIT licence", PDButtonKind.Plain))).Margin(24, 24, 24, 24);
    }

    /// <summary>"Check for Updates…", and "Install Update 0.19.0…" as soon as there is one. Also on Settings, General.</summary>
    internal static PDButton UpdateButton(Updater updater)
    {
        var button = new PDButton(UpdateMenu.Entry(updater).Title, () => UpdateMenu.Entry(updater).Run?.Invoke(), "Look for a newer version", small: true);
        void Paint(UpdateState _)
        {
            var entry = UpdateMenu.Entry(updater);
            button.Label(entry.Title);
            button.IsEnabled = entry.Enabled;
        }
        button.Loaded += (_, _) =>
        {
            updater.Changed += Paint;
            Paint(updater.State);
        };
        button.Unloaded += (_, _) => updater.Changed -= Paint;
        button.IsEnabled = UpdateMenu.Entry(updater).Enabled;
        return button;
    }

    private static T Centered<T>(T control) where T : FrameworkElement
    {
        control.HorizontalAlignment = HorizontalAlignment.Center;
        return control;
    }
}
