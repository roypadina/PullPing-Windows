using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using PadinaDesign;
using PullPing.App.Parts;
using static PadinaDesign.PD;

namespace PullPing.App;

/// <summary>PullPing's own views with a fresh, memory-only store for every drawing.</summary>
internal static class GuideSamples
{
    private const string ReviewId = "G1", FixId = "G2", MergeId = "G3";

    internal static FrameworkElement TrayAndPanel()
    {
        var store = Sample(withWaiting: true);
        var summary = LookSummary.Of(store, store.PanelScope);
        var counts = summary.Counts.Select(c => new PDCount((PDRole)c.Role, c.Count, c.Words));
        var panelHeader = Fill(Text(summary.Headline, PDFont.Headline).Margin(10, 0, 8),
            left: new PDRing(counts, 32),
            right: PDMenu.Button(() => PanelMenu.Entries(PanelMenu.Tray(store)), PanelList.MoreTip, PDButtonKind.OnHero));
        var header = new Border { Padding = new Thickness(12, 6, 12, 6), Child = panelHeader }
            .Color(Border.BackgroundProperty, PDColor.Hero);

        var panel = Frame(V(0, header, Rows(store, PanelList.Rows(store), take: 2).Margin(8, 5, 8, 6)), 426);
        panel.HorizontalAlignment = HorizontalAlignment.Right;
        header.CornerRadius = new CornerRadius(PDRadius.Card - 1, PDRadius.Card - 1, 0, 0);
        header.BorderThickness = new Thickness(0, 0, 0, 1);
        header.SetResourceReference(Border.BorderBrushProperty, PDColor.Stroke);

        var icon = new Image { Width = 20, Height = 20 };
        void Paint() => icon.Source = TrayPicture.Picture(store.Tray.Look, 20, TrayPicture.InkOn(!PDLook.Dark));
        Paint();
        icon.Loaded += (_, _) => { PDLook.Changed += Paint; Paint(); };
        icon.Unloaded += (_, _) => PDLook.Changed -= Paint;
        var tray = Box(Fill(new Border(), right: H(12, Icon(PDGlyph.Up, 12), icon,
            Icon("\uE701", 16), Icon("\uE767", 16), Text("9:41", PDFont.BodyStrong))),
            PDColor.Surface, PDRadius.Field, 12, 5, PDColor.Stroke);
        return Fit(V(4, panel, tray), width: 484);
    }

    internal static FrameworkElement Accounts()
    {
        var page = (PDPane)AccountsPage.Make(Sample(), owner: null);
        var groups = (PDStack)page.Content;
        var group = (PDGroup)groups.Children[0];
        groups.Children.Clear();
        return Fit(Frame(group.Margin(10, 10, 10, 10), 468));
    }

    internal static FrameworkElement NeedsMe()
    {
        var store = Sample();
        return Fit(Frame(Rows(store, PanelList.Rows(store), take: 3, whole: true).Margin(8, 7, 8, 7), 440));
    }

    internal static FrameworkElement Notification() =>
        Fit(Notice(Sample(), ReviewId, AlertStyle.Island).Margin(0, -12, 0, -12));

    internal static FrameworkElement PopupStyles()
    {
        var store = Sample();
        var now = store.Now;
        var previews = V(3,
            Preview("Island · every case", PopupCase.Direct, AlertStyle.Island),
            Preview("Hairline · a choice", PopupCase.Review, AlertStyle.Hairline),
            Preview("Capsule · a choice", PopupCase.Fix, AlertStyle.Capsule));
        var cases = RawValue.All<PopupCase>().Select(one => StyleSetting(one.Label, SettingsChoices.PopupStyles,
            store.Settings.AlertStyleFor(one)));
        var settings = V(4, Frame(V(1, [.. cases]).Margin(8, 4, 8, 4), 390),
            Frame(StyleSetting(SettingsChoices.GroupLabel, SettingsChoices.Groups, store.Settings.GroupRows).Margin(8, 3, 8, 3), 390));
        return Fit(H(8, previews, settings));

        FrameworkElement Preview(string caption, PopupCase one, AlertStyle style) =>
            V(0, Text(caption, PDFont.SmallStrong with { Size = 12 }).Margin(2, 0, 0, 0), StyleCard(one, style, now));

        FrameworkElement StyleSetting<T>(string name, IEnumerable<(T Value, string Words)> choices, T selected)
        {
            var picker = SettingViews.PickerBox(store, name, choices, () => selected, _ => { });
            var combo = (ComboBox)((ContentControl)picker).Content;
            (combo.Height, combo.FontSize, combo.MinWidth) = (24, 12, 112);
            var preview = SettingViews.Button("Preview", () => { }, name);
            (preview.Height, preview.Padding, preview.FontSize) = (24, new Thickness(6, 1, 6, 1), 12);
            preview.Label("Preview");
            var label = Said(name, PDFont.BodyStrong with { Size = 12 }, wrap: true);
            return Fill(label, right: H(4, picker, preview).Margin(4, 0, 0));
        }
    }

    internal static FrameworkElement MainWindow()
    {
        var store = Sample();
        var all = SidebarGroup.All(store).First(group => group.Scope.IsAll);
        var side = new SideBar("Accounts and Lists", _ => { }) { Width = 178, Padding = new Thickness(5, 4, 5, 4), VerticalScrollBarVisibility = ScrollBarVisibility.Hidden };
        side.Set([new(all.Scope.Key, all.Title, [.. all.Rows.Select(row =>
            new SideBar.Item(row.Item.Id, row.Title, MainLook.Glyph(row.Glyph), row.Needs, row.IsNew))], CanFold: false)]);
        side.Selected = store.ListSelection.Id;
        foreach (var group in ((StackPanel)side.Content).Children.OfType<StackPanel>())
            foreach (var button in group.Children.OfType<Button>())
                (button.MinHeight, button.Padding) = (24, new Thickness(5, 1, 5, 1));

        var rows = Rows(store, MainList.Rows(store, MainList.Sections(store, "")), take: 2, main: true, width: 304);
        var title = PDWindowBar.Plain("Pull Requests");
        title.Height = 31;
        title.SetResourceReference(Border.BackgroundProperty, PDColor.Hero);
        var window = Frame(V(0, title, H(0, side, rows.Margin(8, 6, 8, 6))));
        // Its sidebar has the colours of the page behind it.
        window.Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 12, ShadowDepth = 3, Direction = 270, Opacity = 0.3 };
        return Fit(window);
    }

    internal static FrameworkElement Reminder()
    {
        var store = Sample();
        var row = PanelList.Rows(store).SelectMany(section => section.Rows).Single(item => item.Id == FixId);
        var card = new PanelCards(store, () => { }).Card(Compact(row), selected: true, open: false, firstStep: null);
        var entries = PanelMenu.Entries(Menus.Row(store, [FixId]));
        var remind = entries.Single(entry => entry?.Title == "Remind Me")!;
        var parent = Menu(entries, remind.Title);
        var submenu = Menu(remind.Items!, Remind.Title(Remind.Option.Tomorrow));
        var scene = new Grid
        {
            Width = 486,
            Children =
            {
                At(card, 0, 0, 442),
                At(parent, 109, 29, 195),
                At(submenu, 303, 90, 168),
            }
        };
        return Fit(scene);

        static FrameworkElement At(FrameworkElement face, double left, double top, double width)
        {
            (face.Width, face.HorizontalAlignment, face.VerticalAlignment, face.Margin) =
                (width, HorizontalAlignment.Left, VerticalAlignment.Top, new Thickness(left, top, 0, 0));
            return face;
        }
    }

    internal static FrameworkElement Agents()
    {
        var store = Sample();
        store.MutateAutomationFile(file =>
        {
            file.Enabled = true;
            file.Handler = file.Handler with { Enabled = true };
        });
        var handler = store.Handler;
        const string title = "Handle with Agent";
        var setting = new PDLine(title, RuleText.Summary(handler, store.AutomationFile),
            H(8, SettingViews.Button("Edit…", () => { }, AutomationsText.HandlerEditTip),
                RulesPage.Switch(title, handler.Enabled, _ => { }, title)));
        var content = NoticeContent(store, ReviewId, agent: true) with { Code = null };
        var notice = new NoticeView(content, AlertStyle.Island, false, false, () => { }, () => { });
        return Fit(V(5, Frame(setting, 420), notice.Margin(0, -NoticeFrame.Inset, 0, -NoticeFrame.Inset)));
    }

    private static Store Sample(bool withWaiting = false)
    {
        var now = DateTimeOffset.UtcNow;
        var accounts = new[] { Fixtures.Personal with { Login = "alex" }, Fixtures.Work with { Login = "alex-work" } };
        var store = new Store(new StateStore(null), accounts, new AppSettings());
        var review = Fixtures.Sample(PopupCase.Review, now, ReviewId).Pr with
        {
            FirstTrackedAt = now.AddDays(-1), UpdatedAt = now.AddMinutes(-25), Ci = CIState.Success,
            Reviewers = [new("alex", "", null, true)],
            Events = [Event(ReviewId, EventKind.ReviewRequested, "riley", 25)],
        };
        var fix = Pr(FixId, 482, "Fix login redirect", "fix/login-redirect", "CHANGES_REQUESTED",
            Event(FixId, EventKind.ReviewChangesRequested, "sam", 40, "Handle the expired session case too."));
        var merge = Pr(MergeId, 479, "Update the onboarding copy", "docs/onboarding", "APPROVED",
            Event(MergeId, EventKind.ReviewApproved, "jordan", 90, "Looks good.")) with { LastReadAt = now };
        IEnumerable<TrackedPR> items = [review, fix, merge];
        if (withWaiting)
            items = items.Concat(Fixtures.SamplePrs(now).Where(pr => pr.Id is "PR_10" or "PR_11"));
        store.SetTracked(state =>
        {
            state.Prs = items.ToValueMap(pr => pr.Id, pr => pr);
            state.LastPollAt = accounts.ToValueMap(a => a.Id, _ => now.AddMinutes(-2));
            state.BaselinedAccounts = accounts.Select(a => a.Id).ToValueSet();
        });
        store.Statuses = accounts.ToValueMap(a => a.Id, _ => AccountStatus.Ok);
        return store;

        PREvent Event(string id, EventKind kind, string actor, int minutes, string summary = "") =>
            new(id + "a", id, kind, actor, now.AddMinutes(-minutes), summary, null, false);

        TrackedPR Pr(string id, int number, string title, string branch, string decision, PREvent e) => new(id, accounts[0].Id, now.AddDays(-1))
        {
            Repo = "acme/web-app", Number = number, Title = title, HeadRef = branch,
            Url = new($"https://example.com/acme/web-app/pull/{number}"), AuthorLogin = accounts[0].Login,
            Roles = [Role.Author], Ci = CIState.Success, MergeState = "CLEAN", ReviewDecision = decision, UpdatedAt = e.At,
            Reviewers = [new(e.Actor, decision, e.At, false)], Events = [e],
        };
    }

    private static PDStack Rows(Store store, IEnumerable<RowSection> sections, int take, bool main = false,
        double width = double.NaN, bool whole = false)
    {
        var stack = V(4);
        var cards = new PanelCards(store, () => { });
        foreach (var section in sections)
        {
            var rows = section.Rows.Take(take).ToArray();
            if (rows.Length == 0) break;
            if (section.Title.Length > 0)
                stack.Children.Add(Text($"{section.Title}  {section.Rows.Count}", PDFont.BodyStrong).Margin(3, 0, 0, 0));
            foreach (var row in rows)
                stack.Children.Add(main ? MainRows.Item(store, Compact(row), selected: false, open: false, details: null)
                    : cards.Card(whole ? row with { Dismiss = null, Owner = null, News = null } : Compact(row), selected: false, open: false, firstStep: null));
            take -= rows.Length;
        }
        stack.Width = width;
        return stack;
    }

    private static RowContent Compact(RowContent row) => row with
    {
        Size = RowSize.Dense, Dismiss = null, Owner = null, News = null,
        Pills = row.Pills.Take(1).ToValueList(),
    };

    private static NoticeView Notice(Store store, string id, AlertStyle style, bool agent = false) =>
        new(NoticeContent(store, id, agent), style, pinned: false, rowsOpen: false, () => { }, () => { })
        {
            VerticalAlignment = VerticalAlignment.Top,
        };

    /// <summary>The whole sample card, small: the picture is about its shape.</summary>
    private static Viewbox StyleCard(PopupCase one, AlertStyle style, DateTimeOffset now)
    {
        var content = new NoticeLook(PDLook.AppIcon, null).Of(NotificationText.Content(Fixtures.Sample(one, now), PanelCommands.None, now));
        var card = new NoticeCard(content, NoticeLook.StyleOf(style), () => { }, onPin: _ => { })
        {
            Margin = new Thickness(-NoticeFrame.Inset + 4, -NoticeFrame.Inset + 2, -NoticeFrame.Inset + 4, -NoticeFrame.Inset + 8),
        };
        return new Viewbox { Child = card, Width = 185 };
    }

    private static NotificationContent NoticeContent(Store store, string id, bool agent = false)
    {
        var pr = store.Tracked.Prs[id];
        var model = new PanelModel(pr, pr.Events, true, agent ? null : $"@{store.AccountOf(pr.AccountID)?.Login}", agent ? store.HandlerActions(pr, pr.Events[^1], null) : [])
        {
            Me = store.AccountOf(pr.AccountID)?.Login,
        };
        return NotificationText.Content(model, PanelCommands.None, store.Now);
    }

    private static FrameworkElement Menu(IEnumerable<PDMenuEntry?> entries, string highlight)
    {
        // A real submenu lives in a separate HWND. Draw its entries on the same surface for the picture.
        return Box(V(0, [.. entries.Select(Row)]), PDColor.Surface, PDRadius.Field, 4, 4, PDColor.Stroke);

        UIElement Row(PDMenuEntry? entry)
        {
            if (entry is null) return new Border { Height = 4, BorderThickness = new Thickness(0, 1, 0, 0) }
                .Color(Border.BorderBrushProperty, PDColor.Stroke);
            var active = entry.Title == highlight;
            var ink = active ? PDColor.OnAccent : entry.Enabled ? PDColor.Ink : PDColor.SecondaryInk;
            var row = Fill(Said(entry.Title, PDFont.Body, ink),
                right: entry.Items is null ? null : Icon("\uE76C", 9, ink));
            var face = Box(row, active ? PDColor.Accent : PDColor.Surface, PDRadius.Field, 7, 0);
            face.Height = 19;
            return face;
        }
    }

    private static Border Frame(UIElement content, double width = double.NaN) =>
        new Border { Width = width, Child = content, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(PDRadius.Card) }
            .Color(Border.BackgroundProperty, PDColor.Window).Color(Border.BorderBrushProperty, PDColor.Stroke);

    private static FrameworkElement Fit(FrameworkElement content, double width = double.NaN)
    {
        if (!double.IsNaN(width)) content.Width = width;
        var art = new Viewbox
        {
            Child = content, MaxWidth = 492, MaxHeight = 232, StretchDirection = StretchDirection.DownOnly,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            IsHitTestVisible = false, Focusable = false,
        };
        KeyboardNavigation.SetTabNavigation(art, KeyboardNavigationMode.None);
        KeyboardNavigation.SetControlTabNavigation(art, KeyboardNavigationMode.None);
        KeyboardNavigation.SetDirectionalNavigation(art, KeyboardNavigationMode.None);
        art.PreviewGotKeyboardFocus += (_, e) => e.Handled = true;
        return art;
    }
}
