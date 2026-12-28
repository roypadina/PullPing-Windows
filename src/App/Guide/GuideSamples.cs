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
        var store = Sample();
        var summary = LookSummary.Of(store, store.PanelScope);
        var counts = summary.Counts.Select(c => new PDCount((PDRole)c.Role, c.Count, c.Words));
        var panelHeader = Fill(Text(summary.Headline, PDFont.Headline).Margin(10, 0, 8),
            left: new PDRing(counts, 32),
            right: PDMenu.Button(() => PanelMenu.Entries(PanelMenu.Tray(store)), PanelList.MoreTip, PDButtonKind.OnHero));
        var header = new Border { Padding = new Thickness(12, 6, 12, 6), Child = panelHeader }
            .Color(Border.BackgroundProperty, PDColor.Hero);

        var panel = Frame(V(0, header, Rows(store, PanelList.Rows(store), take: 2).Margin(8, 5, 8, 6)));
        panel.Width = StatusPanelView.PanelWidth;

        var icon = new Image { Width = 20, Height = 20 };
        void Paint() => icon.Source = TrayPicture.Picture(store.Tray.Look, 20, TrayPicture.InkOn(!PDLook.Dark));
        Paint();
        icon.Loaded += (_, _) => { PDLook.Changed += Paint; Paint(); };
        icon.Unloaded += (_, _) => PDLook.Changed -= Paint;
        var tray = Box(icon, PDColor.Surface, PDRadius.Field, 9, 3, PDColor.Stroke);
        tray.HorizontalAlignment = HorizontalAlignment.Right;
        return Fit(V(3, panel, tray));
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
        return Fit(Rows(store, PanelList.Rows(store), take: 3, title: Filter.NeedsMe.Title, width: 450));
    }

    internal static FrameworkElement Notification() =>
        Fit(Notice(Sample(), ReviewId, AlertStyle.Island));

    internal static FrameworkElement PopupStyles()
    {
        var store = Sample();
        (PopupCase Case, AlertStyle Style)[] examples =
        [
            (PopupCase.Direct, AlertStyle.Island),
            (PopupCase.Review, AlertStyle.Hairline),
            (PopupCase.Fix, AlertStyle.Capsule),
        ];
        store.Settings = store.Settings with { AlertStyles = examples.ToValueMap(x => x.Case, x => x.Style) };

        var page = (PDPane)NotificationSettings.Popups(store);
        var groups = (PDStack)page.Content;
        var styles = (PDGroup)groups.Children[0];
        // Keep the actual pickers and Preview buttons for the three examples in the picture.
        styles.Children.Remove(styles.Children.OfType<PDCaption>().Single());
        var rows = (Panel)styles.Children.OfType<Border>().Single().Child;
        foreach (var (one, row) in RawValue.All<PopupCase>().Zip(rows.Children.Cast<UIElement>()))
            if (!examples.Any(x => x.Case == one)) row.Visibility = Visibility.Collapsed;
        var group = (PDGroup)groups.Children[1];
        group.Children.Remove(group.Children.OfType<PDCaption>().Single());
        groups.Children.Clear();
        var settings = Frame(V(6, styles, group).Margin(8, 8, 8, 8), 332);
        var previews = V(3, [.. examples.Select(x => StyleCard(x.Case, x.Style, store.Now))]);
        return Fit(H(5, previews, new Viewbox { Width = 230, Child = settings }));
    }

    internal static FrameworkElement MainWindow()
    {
        var store = Sample();
        var all = SidebarGroup.All(store).First(group => group.Scope.IsAll);
        var side = new SideBar("Accounts and Lists", _ => { }) { Width = 172, VerticalScrollBarVisibility = ScrollBarVisibility.Hidden };
        side.Set([new(all.Scope.Key, all.Title, [.. all.Rows.Select(row =>
            new SideBar.Item(row.Item.Id, row.Title, MainLook.Glyph(row.Glyph), row.Needs, row.IsNew))], CanFold: false)]);
        side.Selected = store.ListSelection.Id;

        var rows = Rows(store, MainList.Rows(store, MainList.Sections(store, "")), take: 2, main: true, width: 332);
        var title = PDWindowBar.Plain("Pull Requests");
        title.SetResourceReference(Border.BackgroundProperty, PDColor.Hero);
        return Fit(Frame(V(0, title, H(0, side, rows.Margin(8, 6, 8, 6)))));
    }

    internal static FrameworkElement Reminder()
    {
        var store = Sample();
        var row = PanelList.Rows(store).SelectMany(section => section.Rows).Single(item => item.Id == FixId);
        var card = new PanelCards(store, () => { }).Card(row, selected: true, open: false, firstStep: null);
        card.Width = 450;
        var entries = Menus.Row(store, [FixId]);
        var remind = entries.Single(entry => entry.Title == "Remind Me");
        var start = entries.IndexOf(remind) - 1;
        var parent = Menu(entries.Skip(start).Take(4), highlight: remind.Title);
        var submenu = Menu(remind.Items!).Margin(0, 32, 0, 0);
        return Fit(V(3, card, H(2, parent, submenu).Margin(22, 0, 0)));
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
        var setting = new PDGroup(title, new PDLine(title, RuleText.Summary(handler, store.AutomationFile),
            H(8, SettingViews.Button("Edit…", () => { }, AutomationsText.HandlerEditTip),
                RulesPage.Switch(title, handler.Enabled, _ => { }, title))));
        var notice = Notice(store, ReviewId, AlertStyle.Island, agent: true);
        return Fit(V(1, Frame(setting.Margin(8, 5, 8, 5), 420), notice.Margin(0, -13, 0, 0)));
    }

    private static Store Sample()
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
        store.SetTracked(state =>
        {
            state.Prs = new[] { review, fix, merge }.ToValueMap(pr => pr.Id, pr => pr);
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
        string? title = null, double width = double.NaN)
    {
        var stack = V(3, title is null ? null : Text(title, PDFont.Headline));
        var cards = new PanelCards(store, () => { });
        foreach (var section in sections)
        {
            var rows = section.Rows.Take(take).ToArray();
            if (rows.Length == 0) break;
            if (section.Title.Length > 0)
                stack.Children.Add(Text($"{section.Title}  {section.Rows.Count}", PDFont.SmallStrong, PDColor.SecondaryInk).Margin(3, 0, 0, 0));
            foreach (var row in rows)
                stack.Children.Add(main ? MainRows.Item(store, row, selected: false, open: false, details: null)
                    : cards.Card(row, selected: false, open: false, firstStep: null));
            take -= rows.Length;
        }
        stack.Width = width;
        return stack;
    }

    private static NoticeView Notice(Store store, string id, AlertStyle style, bool agent = false) =>
        new(NoticeContent(store, id, agent), style, pinned: false, rowsOpen: false, () => { }, () => { })
        {
            VerticalAlignment = VerticalAlignment.Top,
        };

    private static NoticeCard StyleCard(PopupCase one, AlertStyle style, DateTimeOffset now)
    {
        var sample = NotificationText.Content(Fixtures.Sample(one, now), PanelCommands.None, now);
        var content = new NoticeLook(PDLook.AppIcon, null).Of(sample) with
        {
            Who = null, Code = null, Quote = null, Next = null, Pills = [], Actions = [],
        };
        // Put the three card faces close together by using some of the transparent shadow room.
        var card = new NoticeCard(content, NoticeLook.StyleOf(style), () => { }, onPin: _ => { }, compact: true);
        ((NoticeFrame)card.Child).Width = 296;
        card.Margin = new Thickness(-20);
        return card;
    }

    private static NotificationContent NoticeContent(Store store, string id, bool agent = false)
    {
        var pr = store.Tracked.Prs[id];
        var model = new PanelModel(pr, pr.Events, true, null, agent ? store.HandlerActions(pr, pr.Events[^1], null) : [])
        {
            Me = store.AccountOf(pr.AccountID)?.Login,
        };
        return NotificationText.Content(model, PanelCommands.None, store.Now);
    }

    private static FrameworkElement Menu(IEnumerable<MenuEntry> entries, string? highlight = null)
    {
        // WPF paints a submenu in its own window. Lay out the same rows on the picture's surface.
        var menu = PanelMenu.Make(entries);
        var items = menu.Items.OfType<UIElement>().ToArray();
        menu.Items.Clear();
        var rows = items.Select(item => item is MenuItem { Header: TextBlock words } && words.Text == highlight
            ? Box(item, PDColor.SoftHover, PDRadius.Field)
            : item);
        return Box(V(0, [.. rows]), PDColor.Surface, PDRadius.Field, 0, 5, PDColor.Stroke);
    }

    private static Border Frame(UIElement content, double width = double.NaN) =>
        new Border { Width = width, Child = content, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(PDRadius.Card) }
            .Color(Border.BackgroundProperty, PDColor.Window).Color(Border.BorderBrushProperty, PDColor.Stroke);

    private static FrameworkElement Fit(FrameworkElement content)
    {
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
