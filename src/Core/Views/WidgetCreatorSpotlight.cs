using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Core.Config;
using Core.Controls;
using Core.Plugins;
using Core.Plugins.BuiltIn;
using Core.Services;
using Core.SimRacing.Hud;
using Core.SimRacing.Race;
using Core.SimRacing.Hud.Widgets;
using Core.Theme;
using Core.Views.Pages;

namespace Core.Views;

internal static class WidgetCreatorSpotlight
{
    public const string Id = "widget-creator";
    private const double CardWidth = 896, CardHeight = 560, Side = 21, StageHeight = 350, ListWidth = 196, StagePad = 18, Hz = 24, StepSeconds = 2.4, PointsHeight = 64;

    public static bool Due(AppServices app) =>
        AppIdentity.IsVelocita && !AppIdentity.SimHub && app.Config.SimRacing.Hud.ShowPage
        && !app.Config.Ui.SpotlightsSeen.Contains(Id, StringComparer.OrdinalIgnoreCase)
        && app.Plugins.Find(PluginIds.SimRacing) is SimRacingPlugin { Hud: not null };

    private static Action<int>? _showSlide;

    internal static void ShowSlide(int index) => _showSlide?.Invoke(index);

    public static async Task Show(MainWindow window, AppServices app)
    {
        if (!app.Config.Ui.SpotlightsSeen.Contains(Id, StringComparer.OrdinalIgnoreCase))
        {
            app.Config.Ui.SpotlightsSeen.Add(Id);
            app.Save();
        }
        string version = UpdateService.Tag(app.Updates.Installed).TrimStart('v');
        var slides = new (string Title, string Subtitle)[]
        {
            ("Build your own widgets", $"New in {AppIdentity.Name} {version}: the custom widget"),
            ("A new look for your overlay", $"New in {AppIdentity.Name} {version}"),
            ("A new look for the app", $"New in {AppIdentity.Name} {version}: Terminal, or keep Classic"),
            ("What else changed", $"{AppIdentity.Name} {version}"),
        };

        var mark = new BrandMark { Trimmed = true, Height = 40, Margin = new Thickness(0, 0, 14, 0), VerticalAlignment = VerticalAlignment.Center };
        mark.SetResourceReference(BrandMark.ForegroundProperty, "LogoFg");
        mark.SetResourceReference(BrandMark.AccentProperty, "LogoAccent");
        Grid.SetRowSpan(mark, 2);
        var title = new TextBlock { Style = Ui.Res<Style>("H2"), FontSize = 28, TextWrapping = TextWrapping.Wrap };
        Grid.SetColumn(title, 1);
        var subtitle = new TextBlock { Style = Ui.Res<Style>("Muted"), Margin = new Thickness(0, 2, 0, 0) };
        Grid.SetColumn(subtitle, 1);
        Grid.SetRow(subtitle, 1);
        var head = new Grid { Margin = new Thickness(Side, 20, Side, 16) };
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        head.ColumnDefinitions.Add(new ColumnDefinition());
        head.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        head.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        head.Children.Add(mark);
        head.Children.Add(title);
        head.Children.Add(subtitle);
        DockPanel.SetDock(head, Dock.Top);

        var stage = new Stage(app);
        var creator = new StackPanel { VerticalAlignment = VerticalAlignment.Top, Children = { Inset(stage.Root), Points(
            ("I.Layers", "Any widget can be a part, with all of its own settings"),
            ("I.Move", "Drag parts into place and drag a corner to size them"),
            ("I.Eye", "Shows on screen, in VR and as a browser source")) } };

        var looks = new LookStage(app, stage);
        var optional = Ui.IconText("I.Info", new TextBlock { Text = "Want the new look? Open iRacing Overlay, then Overlay settings, and pick Default under Colors. Until then, your overlay looks the same as before.", Style = Ui.Res<Style>("Muted"), TextWrapping = TextWrapping.Wrap }, "TextMuted");
        optional.Margin = new Thickness(Side, 12, Side, 0);
        DockPanel.SetDock(optional, Dock.Bottom);
        var lookTile = Inset(looks.Root);
        lookTile.Height = double.NaN;
        var overlay = new DockPanel { Children = { optional, lookTile } };

        var notes = Inset(ChangelogDialog.Notes(app.Updates, app.Updates.UpdatedFrom, justUpdated: true));
        notes.Height = double.NaN;

        var appLook = AppLook(app);

        var pages = new FrameworkElement[] { creator, overlay, appLook.Root, notes };
        var deck = new Grid();
        foreach (var page in pages) deck.Children.Add(page);

        var dots = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        var dotList = new List<Border>();
        for (int i = 0; i < pages.Length; i++)
        {
            var dot = new Border { Height = 8, Width = 8, CornerRadius = ThemeManager.Round(4), Margin = new Thickness(3, 0, 3, 0) };
            dotList.Add(dot);
            dots.Children.Add(dot);
        }
        var back = new Button { Content = "Back", Style = Ui.Res<Style>("GhostButton") };
        var next = new Button { Style = Ui.Res<Style>("PrimaryButton"), IsDefault = true };
        DockPanel.SetDock(back, Dock.Left);
        DockPanel.SetDock(next, Dock.Right);
        var footer = new DockPanel { Margin = new Thickness(Side, 14, Side, 16), Children = { back, next, dots } };
        DockPanel.SetDock(footer, Dock.Bottom);

        var card = new Tile
        {
            Style = Ui.Res<Style>("LiftedCard"), Width = CardWidth, Height = Math.Min(CardHeight, Ui.DialogMaxHeight(window.ModalRoom)), MaxHeight = Ui.DialogMaxHeight(window.ModalRoom), Padding = new Thickness(0),
            Child = new DockPanel { Children = { head, footer, deck } },
        };
        card.PreviewKeyDown += (_, e) => { if (e.Key == System.Windows.Input.Key.Escape) e.Handled = true; };

        int at = 0;
        void Go(int index)
        {
            at = index;
            for (int i = 0; i < pages.Length; i++)
            {
                pages[i].Visibility = i == at ? Visibility.Visible : Visibility.Hidden;
                dotList[i].Width = i == at ? 22 : 8;
                dotList[i].SetResourceReference(Border.BackgroundProperty, i == at ? "Accent" : "LineStrong");
            }
            title.Text = slides[at].Title;
            subtitle.Text = slides[at].Subtitle;
            System.Windows.Automation.AutomationProperties.SetName(card, title.Text);
            back.Visibility = at > 0 ? Visibility.Visible : Visibility.Hidden;
            next.Content = at < pages.Length - 1 ? "Next" : appLook.Classic() != app.Config.Ui.ClassicLook ? $"Restart {AppIdentity.Name}" : $"Continue to {AppIdentity.Name}";
            looks.Active = at == 1;
            stage.Active = at == 0;
            appLook.Active = at == 2;
            Motion.FadeIn(pages[at]);
            next.Focus();
        }
        back.Click += (_, _) => { if (at > 0) Go(at - 1); };
        next.Click += (_, _) => { if (at < pages.Length - 1) Go(at + 1); else window.CloseModal(true); };

        card.Loaded += (_, _) => stage.Start();
        card.Unloaded += (_, _) => stage.Stop();
        appLook.Picked(() => { if (at == pages.Length - 1) Go(at); });
        var shown = window.ShowModal(card);
        Go(0);
        _showSlide = Go;
        await shown;
        _showSlide = null;
        stage.Stop();
        appLook.Active = false;
        if (appLook.Classic() != app.Config.Ui.ClassicLook)
        {
            app.SetClassicLook(appLook.Classic(), notify: false);
            app.FlushPendingSave();
            App.RelaunchAfterExit("");
        }
    }

    private sealed class LookPicker
    {
        public required FrameworkElement Root { get; init; }
        public required Action<bool> Run { get; init; }
        public required Func<bool> Classic { get; init; }
        public required Action<Action> Picked { get; init; }
        public bool Active { set => Run(value); }
    }

    private static LookPicker AppLook(AppServices app)
    {
        bool chosen = app.Config.Ui.ClassicLook;
        Action? picked = null;
        var terminal = LookTile("Terminal", "Square panels with dashed edges, a solid accent line under the title bar", Mock(true, out var cursor));
        var classic = LookTile("Classic", "Rounded panels, the corner glow and the contour background", Mock(false, out var glow));
        var tiles = new Grid { Margin = new Thickness(Side, 0, Side, 0), Height = StageHeight };
        tiles.ColumnDefinitions.Add(new ColumnDefinition());
        tiles.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Ui.PanelSpacing) });
        tiles.ColumnDefinitions.Add(new ColumnDefinition());
        Grid.SetColumn(classic, 2);
        tiles.Children.Add(terminal);
        tiles.Children.Add(classic);
        var note = new TextBlock { Style = Ui.Res<Style>("Muted"), TextWrapping = TextWrapping.Wrap };
        void Mark()
        {
            foreach (var (tile, on) in new[] { (terminal, !chosen), (classic, chosen) })
            {
                tile.SetResourceReference(Border.BorderBrushProperty, on ? "Accent" : "Line");
                tile.SetResourceReference(Border.BackgroundProperty, on ? "AccentSoft" : "SurfaceAlt");
            }
            note.Text = chosen == app.Config.Ui.ClassicLook
                ? $"You stay on {(chosen ? "Classic" : "Terminal")}. Click the other one to switch. You can change it later in Settings, Appearance."
                : $"{AppIdentity.Name} restarts in {(chosen ? "Classic" : "Terminal")} after the last page. You can change it later in Settings, Appearance.";
            picked?.Invoke();
        }
        terminal.MouseLeftButtonUp += (_, _) => { chosen = false; Mark(); };
        classic.MouseLeftButtonUp += (_, _) => { chosen = true; Mark(); };
        Mark();
        var noteRow = Ui.IconText("I.Info", note, "TextMuted");
        noteRow.Margin = new Thickness(Side, 12, Side, 0);
        var tip = Ui.IconText("I.Zap", new TextBlock { Text = "Tip: Terminal runs lighter on your PC.", Style = Ui.Res<Style>("Muted"), TextWrapping = TextWrapping.Wrap }, "AccentText");
        tip.Margin = new Thickness(Side, 6, Side, 0);
        var blink = new DoubleAnimationUsingKeyFrames { RepeatBehavior = RepeatBehavior.Forever, Duration = TimeSpan.FromSeconds(1.1) };
        blink.KeyFrames.Add(new DiscreteDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.Zero)));
        blink.KeyFrames.Add(new DiscreteDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(0.55))));
        var breathe = new DoubleAnimation(0.22, 0.4, TimeSpan.FromSeconds(2.2)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever, EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut } };
        void Run(bool on)
        {
            bool moving = on && Motion.Flourish;
            cursor.BeginAnimation(UIElement.OpacityProperty, moving ? blink : null);
            glow.BeginAnimation(UIElement.OpacityProperty, moving ? breathe : null);
        }
        return new LookPicker
        {
            Root = new StackPanel { VerticalAlignment = VerticalAlignment.Top, Children = { tiles, noteRow, tip } }, Run = Run,
            Classic = () => chosen, Picked = a => picked = a,
        };
    }

    private static Border LookTile(string name, string detail, FrameworkElement mock)
    {
        var mockFrame = new Border { ClipToBounds = true, CornerRadius = ThemeManager.Round(6), Child = mock };
        mockFrame.SetResourceReference(Border.BackgroundProperty, "Bg");
        var label = new StackPanel { Margin = new Thickness(4, 10, 4, 2), Children =
        {
            new TextBlock { Text = name, Style = Ui.Res<Style>("H3") },
            new TextBlock { Text = detail, Style = Ui.Res<Style>("Muted"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0) },
        } };
        DockPanel.SetDock(label, Dock.Bottom);
        var tile = new Border
        {
            Padding = new Thickness(10), CornerRadius = ThemeManager.Round(8), BorderThickness = new Thickness(1.5), Cursor = System.Windows.Input.Cursors.Hand,
            Child = new DockPanel { Children = { label, mockFrame } },
        };
        System.Windows.Automation.AutomationProperties.SetName(tile, name + " look");
        return tile;
    }

    private static TextBlock Text(string text, string brush, double size = 12, bool bold = false)
    {
        var t = new TextBlock { Text = text, FontSize = size, FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, VerticalAlignment = VerticalAlignment.Center };
        t.SetResourceReference(TextBlock.ForegroundProperty, brush);
        return t;
    }

    private static FrameworkElement TickRow(string text, bool on, bool square)
    {
        var box = new Border { Width = 14, Height = 14, CornerRadius = ThemeManager.Unscaled(square ? 0 : 3), BorderThickness = new Thickness(1.2), Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
        box.SetResourceReference(Border.BorderBrushProperty, on ? "Accent" : "InputEdge");
        if (on)
        {
            box.SetResourceReference(Border.BackgroundProperty, "Accent");
            var check = new Path { Data = Ui.Res<Geometry>("I.Check"), Stretch = Stretch.Uniform, StrokeThickness = 1.6, Margin = new Thickness(2) };
            check.SetResourceReference(Shape.StrokeProperty, "OnAccent");
            box.Child = check;
        }
        return new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 7, 0, 0), Children = { box, Text(text, "Text") } };
    }

    private static FrameworkElement PickRow(bool square)
    {
        var pick = new Border { CornerRadius = ThemeManager.Unscaled(square ? 0 : 6), BorderThickness = Hairline.Edges(), Padding = new Thickness(9, 3, 9, 3), HorizontalAlignment = HorizontalAlignment.Right, Child = Text("Last page used", "Text") };
        pick.SetResourceReference(Border.BorderBrushProperty, "InputEdge");
        return new Grid { Margin = new Thickness(0, 8, 0, 0), Children = { new Border { VerticalAlignment = VerticalAlignment.Center, Child = Text("Open on", "Text") }, pick } };
    }

    private static FrameworkElement Mock(bool terminal, out UIElement moving)
    {
        var root = new Grid();
        if (terminal)
        {
            var dots = new Canvas { IsHitTestVisible = false, Opacity = 0.35 };
            var random = new Random(7);
            for (int i = 0; i < 70; i++)
            {
                var block = new Rectangle { Width = 3, Height = 3 };
                block.SetResourceReference(Shape.FillProperty, "AccentSoft");
                Canvas.SetLeft(block, random.Next(0, 460));
                Canvas.SetTop(block, random.Next(30, 300));
                dots.Children.Add(block);
            }
            root.Children.Add(dots);
        }
        else
        {
            var lines = new Canvas { IsHitTestVisible = false, Opacity = 0.5 };
            for (int i = 0; i < 9; i++)
            {
                double y = 40 + i * 32;
                var wave = new Path { StrokeThickness = 1, Data = Geometry.Parse(FormattableString.Invariant($"M-10,{y} C90,{y - 22} 160,{y + 26} 260,{y} S420,{y - 20} 520,{y + 8}")) };
                wave.SetResourceReference(Shape.StrokeProperty, "Line");
                lines.Children.Add(wave);
            }
            root.Children.Add(lines);
            var halo = new Ellipse { Width = 300, Height = 160, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(-110, -90, 0, 0), Effect = new System.Windows.Media.Effects.BlurEffect { Radius = 60 }, IsHitTestVisible = false, Opacity = 0.3 };
            halo.SetResourceReference(Shape.FillProperty, "Accent");
            root.Children.Add(halo);
        }

        var nav = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(12, 10, 12, 0) };
        var tabs = new[] { "Overlay", "Stats", "Setups" };
        for (int i = 0; i < tabs.Length; i++)
        {
            if (!terminal) nav.Children.Add(Text("/", "TextFaint", 12));
            var tab = new StackPanel { Margin = new Thickness(terminal ? (i == 0 ? 0 : 8) : 4, 0, terminal ? 0 : 4, 0) };
            tab.Children.Add(Text($"[ {tabs[i]} ]", i == 0 ? "AccentText" : "TextMuted", 12, i == 0));
            if (terminal && i == 0)
            {
                var under = new Border { Height = 2, Margin = new Thickness(0, 3, 0, 0) };
                under.SetResourceReference(Border.BackgroundProperty, "Accent");
                tab.Children.Add(under);
            }
            nav.Children.Add(tab);
        }
        var rule = new Border { Height = terminal ? 1.5 : 2, Margin = new Thickness(0, terminal ? 3 : 8, 0, 0) };
        rule.SetResourceReference(Border.BackgroundProperty, "Accent");
        if (!terminal)
        {
            var fade = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0) };
            fade.GradientStops.Add(new GradientStop(Colors.Black, 0));
            fade.GradientStops.Add(new GradientStop(Colors.Transparent, 1));
            rule.OpacityMask = fade;
        }

        FrameworkElement Panel(string heading, params FrameworkElement[] rows)
        {
            var body = new StackPanel { Margin = new Thickness(14, 11, 14, 12) };
            var head = new StackPanel { Orientation = Orientation.Horizontal, Children = { Text("// " + heading, "Heading", 14, true) } };
            body.Children.Add(head);
            foreach (var row in rows) body.Children.Add(row);
            if (terminal)
            {
                var edge = new Rectangle { StrokeThickness = 1, StrokeDashArray = new DoubleCollection { 3, 3 }, SnapsToDevicePixels = true };
                edge.SetResourceReference(Shape.StrokeProperty, "InputEdge");
                var box = new Grid { Margin = new Thickness(12, 0, 12, 10), Children = { edge, body } };
                box.SetResourceReference(System.Windows.Controls.Panel.BackgroundProperty, "Surface");
                return box;
            }
            var card = new Border { Margin = new Thickness(12, 0, 12, 10), CornerRadius = ThemeManager.Unscaled(8), BorderThickness = Hairline.Edges(), Child = body, Opacity = 0.96 };
            card.SetResourceReference(Border.BackgroundProperty, "Surface");
            card.SetResourceReference(Border.BorderBrushProperty, "LineStrong");
            return card;
        }

        var startup = Panel("Startup", TickRow("Start with Windows", true, terminal), TickRow("Close in background", false, terminal));
        var caret = Text("_", "AccentText", 14, true);
        if (terminal) ((StackPanel)((StackPanel)((Grid)startup).Children[1]).Children[0]).Children.Add(caret);
        else caret.Visibility = Visibility.Collapsed;
        var window = Panel("Window", PickRow(terminal), TickRow("Keep on top", false, terminal));
        var content = new StackPanel { Children = { nav, rule, new FrameworkElement { Height = 12 }, startup, window } };
        root.Children.Add(content);
        moving = terminal ? caret : root.Children[1];
        return root;
    }

    private static Tile Inset(FrameworkElement child) =>
        new() { Style = Ui.Res<Style>("Inset"), Padding = new Thickness(0), ClipToBounds = true, Height = StageHeight, Margin = new Thickness(Side, 0, Side, 0), Child = child };

    private static FrameworkElement Points(params (string Icon, string Text)[] items)
    {
        var points = new System.Windows.Controls.Primitives.UniformGrid { Columns = items.Length, Margin = new Thickness(Side, 16, Side, 4), Height = PointsHeight - 20 };
        foreach (var (icon, text) in items)
        {
            var line = Ui.IconText(icon, new TextBlock { Text = text, Style = Ui.Res<Style>("Body"), TextWrapping = TextWrapping.Wrap }, "AccentText");
            line.Margin = new Thickness(0, 0, 14, 0);
            line.VerticalAlignment = VerticalAlignment.Top;
            points.Children.Add(line);
        }
        return points;
    }

    private sealed class LookStage
    {
        private const double Gap = 14, Pad = 16;
        private readonly List<LiveWidget> _widgets = new();
        private readonly Canvas _canvas = new() { ClipToBounds = true };
        private readonly LiveWidget _standings, _fuel, _incidents, _notes, _alerts, _edge;
        public FrameworkElement Root => _canvas;
        public bool Active { get; set; }

        public LookStage(AppServices app, Stage clock)
        {
            LiveWidget Make(string kind, double w = 0, double h = 0, params (string Key, string Value)[] options)
            {
                var def = HudCatalog.Find(kind)!;
                var config = new HudWidgetConfig { Id = "spotlight-" + kind, Kind = kind, W = w > 0 ? w : def.W, H = h > 0 ? h : def.H };
                foreach (var (key, value) in options) config.Options[key] = value;
                var live = new LiveWidget(config);
                _widgets.Add(live);
                _canvas.Children.Add(live.Image);
                live.Image.SizeChanged += (_, e) => { if (Math.Abs(e.NewSize.Height / Math.Max(1, e.NewSize.Width) - live.Ratio) > 0.01 || live.Ratio == 0) { live.Ratio = e.NewSize.Height / Math.Max(1, e.NewSize.Width); Place(); } };
                return live;
            }
            _standings = Make("standings");
            _fuel = Make("fuel");
            _incidents = Make("incidents", 0, 0, ("style", IncidentsWidget.Budget));
            _notes = Make("notes");
            _alerts = Make("alerts");
            _edge = Make("overtake", 84, 300, ("style", OvertakeWidget.Edge), ("length", "300"));
            _canvas.SizeChanged += (_, _) => Place();
            clock.Frames += (host, race, pixels) => { if (Active) foreach (var w in _widgets) w.Render(host, race, pixels); };
        }

        private void Place()
        {
            double width = _canvas.ActualWidth - Pad * 2, height = _canvas.ActualHeight - Pad * 2;
            if (width <= 0 || height <= 0) return;
            double left = height / (_standings.W * _standings.Shape);
            double middle = (height - Gap) / (_fuel.W * _fuel.Shape + _incidents.W * _incidents.Shape);
            double column = Math.Max(_notes.W, _alerts.W);
            double right = Math.Min(middle, (width - _standings.W * left - _fuel.W * middle - Gap * 3) / (column + _edge.W));
            _edge.Resize(Math.Round(height / right), ("length", Math.Round(height / right).ToString(System.Globalization.CultureInfo.InvariantCulture)));
            double used = _standings.W * left + _fuel.W * middle + (column + _edge.W) * right + Gap * 3;
            double x = Pad + Math.Max(0, (width - used) / 2), y = Pad, bottom = y + height;
            _standings.Fit(left);
            _fuel.Fit(middle);
            _incidents.Fit(middle);
            _notes.Fit(right);
            _alerts.Fit(right);
            _edge.Fit(right);
            Put(_standings, x, y);
            x += _standings.W * left + Gap;
            Put(_fuel, x, y);
            Put(_incidents, x, bottom - _incidents.W * _incidents.Shape * middle);
            x += _fuel.W * middle + Gap;
            Put(_notes, x, y);
            Put(_alerts, x, bottom - _alerts.W * _alerts.Shape * right);
            x += column * right + Gap;
            Put(_edge, x, y + Math.Max(0, (height - _edge.W * _edge.Shape * right) / 2));
        }

        private static void Put(LiveWidget widget, double x, double y)
        {
            Canvas.SetLeft(widget.Image, Math.Round(x));
            Canvas.SetTop(widget.Image, Math.Round(y));
        }
    }

    private sealed class LiveWidget
    {
        private readonly HudWidgetConfig _widget;
        private readonly HudPainter _painter = new();
        private System.Drawing.Bitmap? _bitmap;
        private WriteableBitmap? _target;
        public Image Image { get; } = new() { Stretch = Stretch.None, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
        public double Scale { get; private set; } = 1;
        public double W => _widget.W;
        public double H => _widget.H;
        public double Ratio { get; set; }
        public double Shape => Ratio > 0 ? Ratio : _widget.H / _widget.W;

        public LiveWidget(HudWidgetConfig widget)
        {
            _widget = widget;
            RenderOptions.SetBitmapScalingMode(Image, BitmapScalingMode.NearestNeighbor);
        }

        public void Resize(double h, params (string Key, string Value)[] options)
        {
            if (Math.Abs(_widget.H - h) < 1) return;
            _widget.H = h;
            foreach (var (key, value) in options) _widget.Options[key] = value;
            Ratio = 0;
        }

        public double Fit(double scale)
        {
            Scale = scale;
            return _widget.W * scale;
        }

        public void Render(HudHost host, RaceState race, double pixels) => Draw(host, race, _widget, _painter, Scale, pixels, ref _bitmap, ref _target, Image);
    }

    private static void Draw(HudHost host, RaceState race, HudWidgetConfig widget, HudPainter painter, double scale, double pixels, ref System.Drawing.Bitmap? bitmap, ref WriteableBitmap? target, Image image)
    {
        host.RenderPreview(widget, race, painter, (float)(scale * pixels), ref bitmap);
        var b = bitmap!;
        if (target is null || target.PixelWidth != b.Width || target.PixelHeight != b.Height)
        {
            target = new WriteableBitmap(b.Width, b.Height, 96 * pixels, 96 * pixels, PixelFormats.Pbgra32, null);
            image.Source = target;
        }
        var data = b.LockBits(new System.Drawing.Rectangle(0, 0, b.Width, b.Height), System.Drawing.Imaging.ImageLockMode.ReadOnly, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
        try { target.WritePixels(new Int32Rect(0, 0, b.Width, b.Height), data.Scan0, data.Stride * b.Height, data.Stride); }
        finally { b.UnlockBits(data); }
        image.Width = b.Width / pixels;
        image.Height = b.Height / pixels;
    }

    private sealed class Stage
    {
        private readonly AppServices _app;
        private readonly HudWidgetConfig _widget = new() { Id = "spotlight-custom", Kind = CustomWidget.Kind, W = CustomWidget.StartW, H = CustomWidget.StartH, Parts = Example() };
        private readonly HudPainter _painter = new();
        private readonly Image _image = new() { Stretch = Stretch.None, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
        private readonly Canvas _frames = new() { IsHitTestVisible = false };
        private readonly StackPanel _list = new();
        private readonly List<Border> _rows = new();
        private readonly Rectangle _picked = new() { StrokeThickness = 1.5, SnapsToDevicePixels = true };
        private readonly Rectangle _handle = new() { Width = 9, Height = 9, RadiusX = 2, RadiusY = 2 };
        private readonly System.Windows.Threading.DispatcherTimer _timer = new(System.Windows.Threading.DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(1000 / Hz) };
        private PreviewSource? _preview;
        private System.Drawing.Bitmap? _bitmap;
        private WriteableBitmap? _target;
        private double _scale = 1, _pixels = 1;
        private int _pick = -1;
        private long _pickedAt;

        public FrameworkElement Root { get; }
        public bool Active { get; set; } = true;
        public event Action<HudHost, RaceState, double>? Frames;

        public Stage(AppServices app)
        {
            _app = app;
            _picked.SetResourceReference(Shape.StrokeProperty, "Accent");
            _handle.SetResourceReference(Shape.FillProperty, "Accent");
            RenderOptions.SetBitmapScalingMode(_image, BitmapScalingMode.NearestNeighbor);

            var listHead = new TextBlock { Text = "Parts", Style = Ui.Res<Style>("Eyebrow"), Margin = new Thickness(4, 0, 0, 8) };
            _list.Children.Add(listHead);
            foreach (var part in _widget.Parts!)
            {
                var row = new Border
                {
                    Padding = new Thickness(9, 6, 6, 6), Margin = new Thickness(0, 0, 0, 2), CornerRadius = ThemeManager.Round(4),
                    Child = new TextBlock { Text = HudCatalog.Find(part.Kind)?.Name ?? part.Kind, Style = Ui.Res<Style>("Body") },
                };
                _rows.Add(row);
                _list.Children.Add(row);
            }
            var add = new Border { Padding = new Thickness(10, 5, 10, 5), Margin = new Thickness(0, 8, 0, 0), CornerRadius = ThemeManager.Round(8), HorizontalAlignment = HorizontalAlignment.Left, BorderThickness = Hairline.Edges() };
            add.SetResourceReference(Border.BorderBrushProperty, "InputEdge");
            add.Child = Ui.IconText("I.Plus", new TextBlock { Text = "Add a part", Style = Ui.Res<Style>("Body") }, "AccentText");
            _list.Children.Add(add);
            var side = new Border { Width = ListWidth, Padding = new Thickness(12, 14, 12, 12), BorderThickness = Hairline.Edges(Sides.Right), Child = _list };
            side.SetResourceReference(Border.BorderBrushProperty, "Line");

            _frames.Children.Add(_picked);
            _frames.Children.Add(_handle);
            var view = new Grid { Margin = new Thickness(StagePad), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Children = { _image, _frames } };
            var right = new Grid { Children = { view } };
            Grid.SetColumn(right, 1);
            var root = new Grid { Children = { side, right } };
            root.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            root.ColumnDefinitions.Add(new ColumnDefinition());
            Root = root;
            _timer.Tick += (_, _) => Frame();
        }

        private static List<HudWidgetConfig> Example() => new()
        {
            CustomWidget.Part("inputs", 0, 0, 1, 0.42),
            CustomWidget.Part("block", 0, 0.46, 0.36, 0.54),
            CustomWidget.Part("session", 0.38, 0.46, 0.62, 0.54),
        };

        private HudHost? Host => _app.Plugins.Find(PluginIds.SimRacing) is SimRacingPlugin { Hud: { } hud } ? hud : null;

        public void Start()
        {
            _preview ??= new PreviewSource(() => _app.Config.SimRacing.Hud);
            if (PresentationSource.FromVisual(Root)?.CompositionTarget is { } target) _pixels = target.TransformToDevice.M11;
            Frame();
            _timer.Start();
        }

        public void Stop()
        {
            _timer.Stop();
            _bitmap?.Dispose();
            _bitmap = null;
        }

        private void Frame()
        {
            if (Host is not { } host || _preview is null) return;
            try
            {
                _preview.Advance(null);
                Frames?.Invoke(host, _preview.Race, _pixels);
                if (!Active) return;
                double room = Math.Max(200, CardWidth - Side * 2 - ListWidth - StagePad * 2);
                _scale = Math.Min(room / _widget.W, (StageHeight - StagePad * 2) / _widget.H);
                Draw(host, _preview.Race, _widget, _painter, _scale, _pixels, ref _bitmap, ref _target, _image);
                long now = Environment.TickCount64;
                if (_pick < 0 || now - _pickedAt > StepSeconds * 1000)
                {
                    _pickedAt = now;
                    Pick((_pick + 1) % _widget.Parts!.Count, _pick >= 0);
                }
            }
            catch (Exception ex)
            {
                _timer.Stop();
                App.LogError(ex);
            }
        }

        private void Pick(int index, bool animate)
        {
            _pick = index;
            for (int i = 0; i < _rows.Count; i++)
            {
                var row = _rows[i];
                bool on = i == index;
                row.BorderThickness = new Thickness(on ? 3 : 0, 0, 0, 0);
                row.Padding = new Thickness(on ? 6 : 9, 6, 6, 6);
                if (on)
                {
                    row.SetResourceReference(Border.BackgroundProperty, "AccentSoft");
                    row.SetResourceReference(Border.BorderBrushProperty, "Accent");
                }
                else row.Background = Brushes.Transparent;
            }
            var box = CustomWidget.Box(_widget.Parts![index], new System.Drawing.SizeF((float)_widget.W, (float)_widget.H));
            double k = _scale;
            Put(_picked, Canvas.LeftProperty, box.X * k, animate);
            Put(_picked, Canvas.TopProperty, box.Y * k, animate);
            Put(_picked, FrameworkElement.WidthProperty, Math.Max(1, box.Width * k), animate);
            Put(_picked, FrameworkElement.HeightProperty, Math.Max(1, box.Height * k), animate);
            Put(_handle, Canvas.LeftProperty, box.Right * k - 8, animate);
            Put(_handle, Canvas.TopProperty, box.Bottom * k - 8, animate);
        }

        private static void Put(FrameworkElement element, DependencyProperty property, double to, bool animate)
        {
            double from = element.GetValue(property) is double d && double.IsFinite(d) ? d : to;
            element.SetValue(property, to);
            if (!animate || !Motion.Flourish || Math.Abs(from - to) < 0.5) return;
            element.BeginAnimation(property, new DoubleAnimation(from, to, TimeSpan.FromMilliseconds(380))
                { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut }, FillBehavior = FillBehavior.Stop });
        }
    }
}
