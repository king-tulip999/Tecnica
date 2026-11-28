using System.Net.Http;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using Core.Controls;
using Core.Services;
using Core.SimRacing.Race;
using Core.Theme;

namespace Core.Views;

internal static class ChangelogDialog
{
    private const double TitleSize = 28, ShortWidth = 560, LongWidth = 640, Side = 21, Gutter = 8, ShortEntries = 8, OpenAllUpTo = 24, ShownDetails = 3, TitleLength = 70;

    private sealed record Release(ReleaseInfo Info, ReleaseNoteSet Notes);

    public static Task Show(MainWindow window, UpdateService updates, Version? since, bool justUpdated)
    {
        if (justUpdated) updates.MarkSeen();
        string app = AppIdentity.Name;
        var installed = updates.Installed;

        var mark = new BrandMark { Trimmed = true, Height = 40, Margin = new Thickness(0, 0, 14, 0), VerticalAlignment = VerticalAlignment.Center };
        mark.SetResourceReference(BrandMark.ForegroundProperty, "LogoFg");
        mark.SetResourceReference(BrandMark.AccentProperty, "LogoAccent");
        Grid.SetRowSpan(mark, 2);
        var title = new TextBlock { Text = justUpdated ? $"What's new in {app}" : $"{app} release notes", Style = Ui.Res<Style>("H2"), FontSize = TitleSize, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 8, 0) };
        Grid.SetColumn(title, 1);
        string running = justUpdated ? "You're now running version " : "You're running version ";
        var subtitle = new TextBlock { Text = running + VersionText(installed, null), Style = Ui.Res<Style>("Muted"), Margin = new Thickness(0, 2, 0, 0) };
        Grid.SetColumn(subtitle, 1);
        Grid.SetRow(subtitle, 1);
        var close = Ui.IconButton("I.X", "Close", () => window.CloseModal(false));
        close.VerticalAlignment = VerticalAlignment.Top;
        close.Margin = new Thickness(0, -4, -8, 0);
        Grid.SetColumn(close, 2);
        Grid.SetRowSpan(close, 2);

        Run? fromRun = null;
        var versions = new TextBlock { Style = Ui.Res<Style>("Body"), VerticalAlignment = VerticalAlignment.Center };
        if (justUpdated && since is { } from)
        {
            versions.Inlines.Add(fromRun = Colored(VersionText(from, null), "TextMuted"));
            versions.Inlines.Add(new InlineUIContainer(Glyph("I.ArrowRight", "TextFaint", 13, new Thickness(8, 0, 8, 0))) { BaselineAlignment = BaselineAlignment.Center });
        }
        var to = Colored(VersionText(installed, null), "AccentText");
        to.FontWeight = FontWeights.SemiBold;
        versions.Inlines.Add(to);
        var releaseCount = Colored("", "TextFaint");
        versions.Inlines.Add(releaseCount);
        var date = new TextBlock { Style = Ui.Res<Style>("Muted"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0) };
        DockPanel.SetDock(date, Dock.Right);
        var versionRow = new DockPanel { Margin = new Thickness(0, 14, 0, 14), Children = { date, versions } };
        Grid.SetRow(versionRow, 2);
        Grid.SetColumnSpan(versionRow, 3);

        var head = new Grid { Margin = new Thickness(Side, 20, Side, 0) };
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        head.ColumnDefinitions.Add(new ColumnDefinition());
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        for (int i = 0; i < 3; i++) head.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        head.Children.Add(mark);
        head.Children.Add(title);
        head.Children.Add(subtitle);
        head.Children.Add(close);
        head.Children.Add(versionRow);
        var header = Lined(head, top: false);
        DockPanel.SetDock(header, Dock.Top);

        string page = UpdateService.ReleasesPage;
        var github = Ui.LabeledButton("I.External", "Full release notes", () => Ui.OpenUrl(page));
        github.ToolTip = page;
        var go = new Button { Content = $"Continue to {app}", Style = Ui.Res<Style>("PrimaryButton"), IsDefault = true };
        go.Click += (_, _) => window.CloseModal(false);
        DockPanel.SetDock(go, Dock.Right);
        var footerRow = new DockPanel { Margin = new Thickness(Side, 14, Side, 16), LastChildFill = false, Children = { go, github } };
        var footer = Lined(footerRow, top: true);
        DockPanel.SetDock(footer, Dock.Bottom);

        var body = new StackPanel { Margin = new Thickness(Side, 0, Side - Gutter, 4) };
        var scroll = new ScrollViewer { Content = body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(0, 0, Gutter, 0), Focusable = false };

        var card = new Tile
        {
            Style = Ui.Res<Style>("LiftedCard"),
            Width = ShortWidth,
            MaxHeight = Ui.DialogMaxHeight(window.ModalRoom),
            Padding = new Thickness(0),
            Child = new DockPanel { Children = { header, footer, scroll } },
        };
        System.Windows.Automation.AutomationProperties.SetName(card, title.Text);

        var shown = window.ShowModal(card);
        go.Focus();

        async Task Load()
        {
            body.Children.Clear();
            body.Children.Add(Loading());
            List<ReleaseInfo> all;
            try { all = await updates.ReleasesUpToInstalledAsync(since); }
            catch (Exception ex)
            {
                body.Children.Clear();
                bool offline = ex is HttpRequestException or TaskCanceledException;
                body.Children.Add(State(offline ? "Couldn't reach GitHub" : "Couldn't load the release notes",
                    offline ? "The notes can't load without a connection." : ex.Message, ("Try again", () => _ = Load())));
                return;
            }
            var mine = all.FirstOrDefault(r => r.Version == installed);
            if (mine?.Published is { } at) date.Text = "Released " + Dates.Date(at.ToLocalTime());
            to.Text = VersionText(installed, all);
            subtitle.Text = running + VersionText(installed, all);
            if (fromRun is not null && since is { } previous) fromRun.Text = VersionText(previous, all);
            var picked = UpdateService.Between(all, justUpdated ? since ?? PreviousOf(installed, all) : null, installed)
                .Select(r => new Release(r, ReleaseNotes.For(r.Notes, AppIdentity.Kind))).ToList();
            if (picked.Any(r => r.Notes.Count > 0)) picked = picked.Where(r => r.Notes.Count > 0).ToList();
            page = picked.Count == 1 ? picked[0].Info.PageUrl : UpdateService.ListPageFor(picked.FirstOrDefault()?.Info ?? all.FirstOrDefault());
            github.ToolTip = page;
            body.Children.Clear();
            if (mine is null && justUpdated)
            {
                body.Children.Add(State($"No notes for {VersionText(installed, all)} yet", "This version's release notes aren't on GitHub. They show here once they're published."));
                return;
            }
            if (picked.Count == 0 || picked.All(r => r.Notes.Count == 0))
            {
                body.Children.Add(State($"Nothing changed in {app}", "The notes for this update only list changes for the other apps."));
                return;
            }
            int total = picked.Sum(r => r.Notes.Count);
            if (picked.Count > 1 || total > ShortEntries)
            {
                card.Width = LongWidth;
                card.SetValue(Ui.DialogBaseWidthProperty, LongWidth);
            }
            if (picked.Count == 1)
            {
                body.Children.Add(ReleaseBody(picked[0], single: true));
                return;
            }
            releaseCount.Text = "  ·  " + RaceFormat.Count(picked.Count, "release");
            bool openAll = justUpdated && total <= OpenAllUpTo;
            var folds = picked.Select((r, i) => new Fold(r, i == 0 || openAll, i == 0)).ToList();
            var toggleAll = new Button { Style = Ui.Res<Style>("QuietButton"), HorizontalAlignment = HorizontalAlignment.Right, Padding = new Thickness(6, 3, 6, 3), Margin = new Thickness(0, 8, -6, 0) };
            void Label() => toggleAll.Content = folds.All(f => f.Open) ? "Collapse all" : "Expand all";
            toggleAll.Click += (_, _) =>
            {
                bool open = !folds.All(f => f.Open);
                foreach (var fold in folds) fold.Set(open);
                Label();
            };
            Label();
            body.Children.Add(toggleAll);
            foreach (var fold in folds)
            {
                fold.Changed = Label;
                fold.Head.PreviewKeyDown += (_, e) =>
                {
                    if (e.Key is not (Key.Down or Key.Up)) return;
                    int next = folds.IndexOf(fold) + (e.Key == Key.Down ? 1 : -1);
                    if (next < 0 || next >= folds.Count) return;
                    folds[next].Head.Focus();
                    folds[next].Head.BringIntoView();
                    e.Handled = true;
                };
                body.Children.Add(fold.View);
            }
        }

        _ = Load();
        return shown;
    }

    private static string VersionText(Version version, List<ReleaseInfo>? known) =>
        known?.FirstOrDefault(r => r.Version == version)?.Tag.TrimStart('v', 'V') ?? UpdateService.Tag(version).TrimStart('v');

    private static Version? PreviousOf(Version installed, List<ReleaseInfo> all) =>
        all.Where(r => r.Version < installed).Select(r => (Version?)r.Version).FirstOrDefault();

    private sealed class Fold
    {
        private readonly Release _release;
        private readonly Icon _chevron;
        private FrameworkElement? _body;
        private readonly StackPanel _view;

        public Button Head { get; }
        private readonly FrameworkElement? _framed;

        public FrameworkElement View => _framed ?? _view;
        public bool Open { get; private set; }
        public Action? Changed;

        public Fold(Release release, bool open, bool first)
        {
            _release = release;
            _chevron = Ui.FoldChevron(open);
            _chevron.VerticalAlignment = VerticalAlignment.Top;
            _chevron.Margin = new Thickness(0, 4, 8, 0);
            var info = release.Info;
            var tag = new TextBlock { Text = info.Tag.TrimStart('v', 'V'), Style = Ui.Res<Style>("H3"), Margin = new Thickness(0, 0, 8, 0) };
            Grid.SetColumn(tag, 1);
            var name = new TextBlock { Text = ShownTitle(release) ?? "", Style = Ui.Res<Style>("Body"), FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap };
            Grid.SetColumn(name, 2);
            var when = new TextBlock { Text = info.Published is { } at ? Dates.Date(at.ToLocalTime()) : "", Style = Ui.Res<Style>("Caption"), Margin = new Thickness(12, 1, 0, 0) };
            when.SetResourceReference(TextBlock.ForegroundProperty, "TextFaint");
            Grid.SetColumn(when, 3);
            var counts = new TextBlock { Text = Counts(release.Notes), Style = Ui.Res<Style>("Caption"), Margin = new Thickness(0, 3, 0, 0), TextWrapping = TextWrapping.Wrap };
            counts.SetResourceReference(TextBlock.ForegroundProperty, "TextFaint");
            Grid.SetColumn(counts, 1);
            Grid.SetColumnSpan(counts, 3);
            Grid.SetRow(counts, 1);
            var face = new Grid();
            face.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            face.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            face.ColumnDefinitions.Add(new ColumnDefinition());
            face.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            face.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            face.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            face.Children.Add(_chevron);
            face.Children.Add(tag);
            face.Children.Add(name);
            face.Children.Add(when);
            face.Children.Add(counts);
            Grid.SetRowSpan(_chevron, 2);
            Head = new Button { Style = Ui.Res<Style>("QuietButton"), Content = face, HorizontalContentAlignment = HorizontalAlignment.Stretch, Padding = new Thickness(6, 10, 6, 10), Margin = new Thickness(-6, 0, -6, 0) };
            Controls.ClickGuard.SetAllowRepeat(Head, true);
            System.Windows.Automation.AutomationProperties.SetName(Head, info.Tag.TrimStart('v', 'V'));
            Head.Click += (_, _) => { Set(!Open); Changed?.Invoke(); };
            _view = new StackPanel { Children = { Head } };
            if (!first)
            {
                var rule = Hairline.Frame(new Border { Child = _view }, Sides.Top);
                rule.SetResourceReference(Border.BorderBrushProperty, "Line");
                _framed = rule;
            }
            Set(open);
        }

        public void Set(bool open)
        {
            Open = open;
            Ui.SetFold(_chevron, open);
            if (open && _body is null)
            {
                _body = ReleaseBody(_release, single: false);
                _view.Children.Add(_body);
            }
            if (_body is not null) _body.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    private static string? ShownTitle(Release release) => release.Notes.HasOtherApps ? null : release.Info.Title;

    private static string Counts(ReleaseNoteSet notes)
    {
        var parts = new List<string>();
        if (notes.CountOf(ChangeKind.New) is > 0 and var n) parts.Add($"{n} new");
        if (notes.CountOf(ChangeKind.Improved) is > 0 and var i) parts.Add($"{i} improved");
        if (notes.CountOf(ChangeKind.Fixed) is > 0 and var f) parts.Add($"{f} fixed");
        if (notes.CountOf(ChangeKind.Important) is > 0 and var c) parts.Add($"{c} to check");
        return string.Join(" · ", parts);
    }

    private static FrameworkElement ReleaseBody(Release release, bool single)
    {
        var stack = new StackPanel { Margin = new Thickness(0, 0, 0, 2) };
        if (single && ShownTitle(release) is { } name)
            stack.Children.Add(new TextBlock { Text = name, Style = Ui.Res<Style>("H2"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 16, 0, 0) });
        var groups = new (ChangeKind Kind, string Title, string Icon, string Brush)[]
        {
            (ChangeKind.Important, "Important changes", "I.Alert", "WarnDeep"),
            (ChangeKind.New, "What's new", "I.Sparkles", "AccentText"),
            (ChangeKind.Improved, "Improvements", "I.CircleArrowUp", "AccentText"),
            (ChangeKind.Fixed, "Fixes", "I.Wrench", "AccentText"),
        };
        bool first = true;
        foreach (var (kind, title, icon, brush) in groups)
        {
            var list = release.Notes.Of(kind).ToList();
            if (list.Count == 0) continue;
            stack.Children.Add(Category(title, icon, brush, list, kind == ChangeKind.Important, first && !single));
            first = false;
        }
        return stack;
    }

    private static FrameworkElement Category(string title, string icon, string brush, List<NoteEntry> list, bool important, bool flush)
    {
        var heading = new TextBlock { Style = Ui.Res<Style>("H3"), Margin = new Thickness(0, 0, 0, 10) };
        heading.Inlines.Add(new InlineUIContainer(Glyph(icon, brush, 16, new Thickness(0, 0, 8, 0))) { BaselineAlignment = BaselineAlignment.Center });
        heading.Inlines.Add(new Run(title));
        var count = Colored("  " + list.Count, "TextFaint");
        count.FontSize = 12;
        count.FontWeight = FontWeights.SemiBold;
        heading.Inlines.Add(count);
        var stack = new StackPanel { Children = { heading } };
        foreach (var entry in Entries(list, important)) stack.Children.Add(entry);
        var section = new Border { Child = stack, Padding = new Thickness(0, flush ? 6 : 16, 0, 12) };
        if (!flush) Hairline.Frame(section, Sides.Top);
        section.SetResourceReference(Border.BorderBrushProperty, "Line");
        return section;
    }

    private static IEnumerable<FrameworkElement> Entries(List<NoteEntry> list, bool important)
    {
        int i = 0;
        while (i < list.Count)
        {
            var e = list[i];
            if (important)
            {
                var head = new TextBlock { Style = Ui.Res<Style>("Caption"), FontWeight = FontWeights.Bold };
                head.SetResourceReference(TextBlock.ForegroundProperty, "WarnDeep");
                head.Inlines.Add(new Run(e.Change ?? "Changed"));
                if (e.Area.Length > 0) head.Inlines.Add(Where(e.Area));
                yield return Entry(head, Rich(e.Text, "TextMuted"), e.Details);
                i++;
                continue;
            }
            if (e.Name is { } name)
            {
                var head = new TextBlock { Style = Ui.Res<Style>("H3"), TextWrapping = TextWrapping.Wrap };
                foreach (var run in Runs(name, "Heading")) head.Inlines.Add(run);
                if (e.Beta) head.Inlines.Add(Where("Beta"));
                if (e.Area.Length > 0) head.Inlines.Add(Where(e.Area));
                yield return Entry(head, e.Text.Length > 0 ? Rich(e.Text, "TextMuted") : null, e.Details);
                i++;
                continue;
            }
            var group = new List<NoteEntry>();
            while (i < list.Count && list[i].Name is null && list[i].Area == e.Area) group.Add(list[i++]);
            string? intro = group[0].Intro;
            if (e.Area.Length == 0 && intro is null)
            {
                foreach (var g in group)
                    yield return g.Text.Length <= TitleLength && g.Details.Count == 0
                        ? Entry(Rich(g.Text.TrimEnd('.'), "Heading", "H3"), null, g.Details)
                        : Entry(null, Rich(g.Text, "TextMuted"), g.Details);
                continue;
            }
            var areaHead = e.Area.Length > 0 ? new TextBlock { Text = e.Area, Style = Ui.Res<Style>("H3"), TextWrapping = TextWrapping.Wrap } : null;
            var lines = new StackPanel();
            if (intro is not null)
            {
                var introText = Rich(intro, "TextMuted");
                introText.Margin = new Thickness(0, 0, 0, 3);
                lines.Children.Add(introText);
            }
            if (group.Count == 1)
            {
                lines.Children.Add(Rich(group[0].Text, "TextMuted"));
                if (group[0].Details.Count > 0) lines.Children.Add(Details(group[0].Details));
            }
            else foreach (var g in group) lines.Children.Add(Bullet(g));
            yield return Entry(areaHead, lines, Array.Empty<string>());
        }
    }

    private static FrameworkElement Entry(FrameworkElement? head, FrameworkElement? text, IReadOnlyList<string> details)
    {
        var stack = new StackPanel { Margin = new Thickness(0, 0, 0, 11) };
        if (head is not null) stack.Children.Add(head);
        if (text is not null)
        {
            if (head is not null) text.Margin = new Thickness(0, 2, 0, text.Margin.Bottom);
            stack.Children.Add(text);
        }
        if (details.Count > 0) stack.Children.Add(Details(details));
        return stack;
    }

    private static FrameworkElement Bullet(NoteEntry entry)
    {
        var dot = new System.Windows.Shapes.Ellipse { Width = 4, Height = 4, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(1, 8, 0, 0) };
        dot.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, "TextFaint");
        var text = new StackPanel { Children = { Rich(entry.Text, "TextMuted") } };
        if (entry.Details.Count > 0) text.Children.Add(Details(entry.Details));
        Grid.SetColumn(text, 1);
        var row = new Grid { Margin = new Thickness(0, 2, 0, 2) };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
        row.ColumnDefinitions.Add(new ColumnDefinition());
        row.Children.Add(dot);
        row.Children.Add(text);
        return row;
    }

    private static FrameworkElement Details(IReadOnlyList<string> details)
    {
        var list = new StackPanel();
        void Add(string detail)
        {
            var line = Rich(detail, "TextMuted", "Caption");
            line.Margin = new Thickness(0, 1, 0, 1);
            list.Children.Add(line);
        }
        foreach (var detail in details.Take((int)ShownDetails)) Add(detail);
        var frame = Hairline.Frame(new Border { Child = list, Padding = new Thickness(12, 0, 0, 0), Margin = new Thickness(0, 5, 0, 0) }, Sides.Left);
        frame.SetResourceReference(Border.BorderBrushProperty, "Line");
        if (details.Count <= ShownDetails) return frame;
        var more = new Button { Style = Ui.Res<Style>("QuietButton"), Content = $"Show {details.Count - (int)ShownDetails} more", HorizontalAlignment = HorizontalAlignment.Left, Padding = new Thickness(6, 3, 6, 3), Margin = new Thickness(-6, 2, 0, 0) };
        more.SetResourceReference(Control.ForegroundProperty, "AccentText");
        var stack = new StackPanel { Children = { frame, more } };
        more.Click += (_, _) =>
        {
            foreach (var detail in details.Skip((int)ShownDetails)) Add(detail);
            stack.Children.Remove(more);
        };
        return stack;
    }

    private static TextBlock Rich(string text, string brush, string style = "Body")
    {
        var block = new TextBlock { Style = Ui.Res<Style>(style), TextWrapping = TextWrapping.Wrap };
        block.SetResourceReference(TextBlock.ForegroundProperty, brush);
        foreach (var run in Runs(text, brush == "TextMuted" ? "Text" : brush)) block.Inlines.Add(run);
        return block;
    }

    private static IEnumerable<Run> Runs(string text, string boldBrush)
    {
        foreach (var (part, bold) in ReleaseNotes.Runs(text))
        {
            var run = new Run(part);
            if (bold)
            {
                run.FontWeight = FontWeights.SemiBold;
                run.SetResourceReference(TextElement.ForegroundProperty, boldBrush);
            }
            yield return run;
        }
    }

    private static Run Where(string area)
    {
        var run = Colored("   " + area, "TextFaint");
        run.FontSize = 12;
        run.FontWeight = FontWeights.SemiBold;
        return run;
    }

    private static Run Colored(string text, string brush)
    {
        var run = new Run(text);
        run.SetResourceReference(TextElement.ForegroundProperty, brush);
        return run;
    }

    private static Icon Glyph(string icon, string brush, double size, Thickness margin)
    {
        var glyph = new Icon { Data = Ui.Res<Geometry>(icon), Width = size, Height = size, Margin = margin };
        glyph.SetResourceReference(Control.ForegroundProperty, brush);
        return glyph;
    }

    private static Border Lined(FrameworkElement child, bool top)
    {
        var border = Hairline.Frame(new Border { Child = child, Margin = top ? new Thickness(0) : new Thickness(Side, 0, Side, 0) }, top ? Sides.Top : Sides.Bottom);
        if (!top) child.Margin = new Thickness(0, child.Margin.Top, 0, child.Margin.Bottom);
        border.SetResourceReference(Border.BorderBrushProperty, "Line");
        return border;
    }

    private static FrameworkElement Loading()
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 16, 0, 14) };
        row.Children.Add(new LoadingSpinner(18) { Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center });
        row.Children.Add(new TextBlock { Text = "Loading the release notes…", Style = Ui.Res<Style>("Muted"), VerticalAlignment = VerticalAlignment.Center });
        return row;
    }

    private static FrameworkElement State(string head, string text, (string Label, Action Run)? action = null)
    {
        var stack = new StackPanel { Margin = new Thickness(0, 16, 0, 14) };
        stack.Children.Add(new TextBlock { Text = head, Style = Ui.Res<Style>("H3"), TextWrapping = TextWrapping.Wrap });
        stack.Children.Add(new TextBlock { Text = text, Style = Ui.Res<Style>("Muted"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 0) });
        if (action is { } a)
        {
            var button = new Button { Content = a.Label, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 12, 0, 0) };
            button.Click += (_, _) => a.Run();
            stack.Children.Add(button);
        }
        return stack;
    }
}
