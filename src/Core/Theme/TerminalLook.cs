using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Threading;
using Core.Theme;
using Core.Views;

namespace Core.Services;

internal static class TerminalLook
{
    private static bool _applying;
    private static ResourceDictionary? _styles;
    private static MainWindow? _main;
    private static bool _cornersAdded;

    public static void Attach(MainWindow main)
    {
        _main = main;
        TabRow.Glide = true;
        TitleNav.Underline = true;
        Views.Pages.StatsPage.TabCrumbs = true;
        ThemeManager.Changed += Reapply;
        EventManager.RegisterClassHandler(typeof(ScrollViewer), ScrollViewer.ScrollChangedEvent, new ScrollChangedEventHandler(Flash));
        EventManager.RegisterClassHandler(typeof(Controls.Tile), FrameworkElement.LoadedEvent, new RoutedEventHandler((sender, _) => MarkCard((Controls.Tile)sender)));
        EventManager.RegisterClassHandler(typeof(Controls.EchoTitle), FrameworkElement.LoadedEvent,
            new RoutedEventHandler((sender, _) => ((UIElement)sender).Visibility = Visibility.Collapsed));
        EventManager.RegisterClassHandler(typeof(TitleNav), FrameworkElement.LoadedEvent, new RoutedEventHandler((_, _) => Schedule()));
        EventManager.RegisterClassHandler(typeof(TitleNav), FrameworkElement.SizeChangedEvent, new SizeChangedEventHandler((_, _) => Schedule()));
        EventManager.RegisterClassHandler(typeof(StackPanel), FrameworkElement.LoadedEvent, new RoutedEventHandler(GroupRowLoaded));
        main.SizeChanged += (_, _) => Schedule();
        main.IsVisibleChanged += (_, _) => Schedule();

        Reapply();
        if (Environment.GetCommandLineArgs().Contains("--fake-update", StringComparer.OrdinalIgnoreCase))
            main.Dispatcher.BeginInvoke(() =>
            {
                var next = UpdateService.Current;
                main.Services.Updates.ShowForScreenshots(new ReleaseInfo(new Version(next.Major, next.Minor, next.Build + 1), "v-next", "", UpdateService.ReleasesPage, null, 0, null));
            }, DispatcherPriority.ApplicationIdle);
    }

    private static void Reapply()
    {
        if (_applying || ThemeManager.Current is null) return;
        _applying = true;
        try
        {
            var spec = ThemeManager.Current;
            bool own = OwnTheme(spec);
            ThemeManager.Apply(spec with
            {
                Radius = 0, ChipRadius = 0, ControlRadius = 0,
                Glow = false, CornerGlow = false, PanelOpacity = 1, SidebarOpacity = 1,
                Exact = true, Outline = "InputEdge",
                Colors = own ? Tune(Colors(spec.Colors)) : Nav(spec.Colors),
            });
            if (own)
            {
                Vivid(Application.Current.Resources);
                Buttons(Application.Current.Resources);
            }
            var merged = Application.Current.Resources.MergedDictionaries;
            if (_styles is not null) merged.Remove(_styles);
            _styles = Styles();
            merged.Remove(_styles);
            merged.Add(_styles);
        }
        finally { _applying = false; }
        Schedule();
    }

    private static bool _scheduled;

    private static void Schedule()
    {
        if (_scheduled || _main is null || !_main.IsVisible) return;
        _scheduled = true;
        _main.Dispatcher.BeginInvoke(() => { _scheduled = false; Restyle(); }, DispatcherPriority.Loaded);
    }

    private static void GroupRowLoaded(object sender, RoutedEventArgs e)
    {
        if (sender.GetType().Name == "GroupRow") Hide((StackPanel)sender, "LineStrong");
    }

    private static void Hide(FrameworkElement on, string key)
    {
        if (!ReferenceEquals(on.Resources[key], Brushes.Transparent)) on.Resources[key] = Brushes.Transparent;
    }

    private static void Restyle()
    {
        if (_main is null || !_main.IsVisible) return;

        if (!ReferenceEquals(_main.Wordmark.Foreground, Brushes.White))
        {
            _main.Wordmark.SetResourceReference(Controls.WordmarkText.LeadForegroundProperty, "NavAccent");
            _main.Wordmark.LeadScale = 1.3;
            _main.Wordmark.Foreground = Brushes.White;
        }
        if (!_main.Backdrop.Pixel) _main.Backdrop.Pixel = true;
        var rule = _main.TitleRule;
        if (!rule.Solid)
        {
            rule.Solid = true;
            rule.Opacity = 0.85;
            rule.VerticalAlignment = VerticalAlignment.Top;
            rule.InvalidateVisual();
        }
        if (Find<TitleNav>(_main).FirstOrDefault() is { } bar && bar.LineY() is { } line && rule.Parent is UIElement holder)
        {
            bar.ShrinkGlyphs();
            double top = Math.Round(bar.TranslatePoint(new Point(0, line), holder).Y) - 5;
            if (Math.Abs(rule.Margin.Top - top) > 0.1 || rule.Margin.Left != 0) rule.Margin = new Thickness(0, top, 0, 0);
        }
        foreach (var nav in Find<TitleNav>(_main))
        {
            Hide(nav, "Accent");
            Hide(nav, "AccentSoft");
            foreach (var row in Find<StackPanel>(nav).Where(p => p.GetType().Name == "GroupRow"))
                Hide(row, "LineStrong");
        }
    }

    private static void AddCorners(MainWindow main)
    {
        var rule = new Border { Height = Hairline.Width, VerticalAlignment = VerticalAlignment.Bottom, Background = Brush("#2A2A2A"), IsHitTestVisible = false };
        Grid.SetRow(rule, 0);
        main.ContentArea.Children.Add(rule);
        var corners = new Corners();
        Grid.SetRowSpan(corners, 2);
        Panel.SetZIndex(corners, 50);
        main.ContentArea.Children.Add(corners);
    }

    private sealed class Corners : FrameworkElement
    {
        public Corners() => IsHitTestVisible = false;

        private static readonly Pen Pink = Freeze(new Pen(Brush("#FF3B93"), 1.5));

        protected override void OnRender(DrawingContext dc)
        {
            double w = ActualWidth, h = ActualHeight, a = 12, o = 1;
            dc.DrawLine(Pink, new Point(o, o), new Point(o + a, o));
            dc.DrawLine(Pink, new Point(o, o), new Point(o, o + a));
            dc.DrawLine(Pink, new Point(w - o, h - o), new Point(w - o - a, h - o));
            dc.DrawLine(Pink, new Point(w - o, h - o), new Point(w - o, h - o - a));
        }
    }

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Controls.Tile, object> Marked = new();

    private static void MarkCard(Controls.Tile tile)
    {
        if (_styles?["Card"] is not Style card || !ReferenceEquals(tile.Style, card) || !Marked.TryAdd(tile, Marked)) return;
        if (System.Windows.Documents.AdornerLayer.GetAdornerLayer(tile) is { } layer) layer.Add(new Plus(tile));
    }

    private sealed class Plus(UIElement on) : System.Windows.Documents.Adorner(on)
    {
        private static readonly Pen Ink = Freeze(Hairline.Pen(Brush("#6E6E6E"), 1.0));

        protected override void OnRender(DrawingContext dc)
        {
            dc.DrawLine(Ink, new Point(-4, 0.5), new Point(5, 0.5));
            dc.DrawLine(Ink, new Point(0.5, -4), new Point(0.5, 5));
        }
    }

    private static void Flash(object sender, ScrollChangedEventArgs e)
    {
        if (e.VerticalChange == 0 || sender is not ScrollViewer viewer) return;
        if (viewer.Template?.FindName("PART_VerticalScrollBar", viewer) is not System.Windows.Controls.Primitives.ScrollBar bar) return;
        var fade = new System.Windows.Media.Animation.DoubleAnimationUsingKeyFrames { FillBehavior = System.Windows.Media.Animation.FillBehavior.Stop };
        fade.KeyFrames.Add(new System.Windows.Media.Animation.DiscreteDoubleKeyFrame(1, TimeSpan.Zero));
        fade.KeyFrames.Add(new System.Windows.Media.Animation.DiscreteDoubleKeyFrame(1, TimeSpan.FromMilliseconds(900)));
        fade.KeyFrames.Add(new System.Windows.Media.Animation.LinearDoubleKeyFrame(0, TimeSpan.FromMilliseconds(1300)));
        bar.BeginAnimation(UIElement.OpacityProperty, fade);
    }

    private static T Freeze<T>(T f) where T : Freezable { f.Freeze(); return f; }

    private static SolidColorBrush Brush(string hex) => Freeze(new SolidColorBrush(Palettes.Hex(hex)));

    private static IEnumerable<T> Find<T>(DependencyObject root) where T : DependencyObject
    {
        int n = VisualTreeHelper.GetChildrenCount(root);
        for (int i = 0; i < n; i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is T hit) yield return hit;
            foreach (var deeper in Find<T>(child)) yield return deeper;
        }
    }

    private static bool OwnTheme(ThemeSpec spec) => spec.Id == Config.AppTheme.Velocita || spec.Id == Config.AppTheme.Tecnica || spec.Id == Config.AppTheme.Graphica;

    private static readonly HashSet<string> Themed = new()
    {
        "Accent", "AccentHover", "AccentPressed", "AccentEdge", "AccentSoft", "AccentText", "OnAccent",
        "Meter1", "Meter2", "Meter3", "GraphText", "GraphSoft", "ScrollThumbBrushDrag",
    };

    private static Dictionary<string, Color> Colors(IReadOnlyDictionary<string, Color> from)
    {
        var c = new Dictionary<string, Color>(from);
        foreach (var (key, hex) in new[]
        {
            ("Bg", "#0F0F0F"), ("Surface", "#1A1A1A"), ("Panel", "#1A1A1A"), ("SurfaceAlt", "#232323"),
            ("TileRaised", "#212121"), ("TileEdge", "#3A3A3A"),
            ("Line", "#323232"), ("LineStrong", "#444444"), ("CardLine", "#333333"), ("InsetEdge", "#2A2A2A"),
            ("Heading", "#F1E4C8"), ("Text", "#DCDCDC"), ("MetricText", "#FFFFFF"), ("TextMuted", "#8E8E8E"), ("TextFaint", "#6E6E6E"), ("EyebrowText", "#FF5AA5"),
            ("SegmentBg", "#1E1E1E"), ("SegmentEdge", "#424242"),
            ("Accent", "#FF3B93"), ("AccentHover", "#FF5AA5"), ("AccentPressed", "#C92A73"), ("AccentEdge", "#FF3B93"),
            ("AccentSoft", "#2E0E1D"), ("AccentText", "#FF6BAE"), ("OnAccent", "#000000"),
            ("Hover", "#262626"), ("HoverRaised", "#2E2E2E"),
            ("Slate", "#D0D0D0"), ("SlateSoft", "#1E1E1E"), ("SlateDeep", "#E6E6E6"), ("FocusEdge", "#FF6BAE"),
            ("Violet", "#FF6BAE"), ("VioletSoft", "#2E0E1D"), ("Steel", "#CACACA"), ("SteelSoft", "#1E1E1E"),
            ("Sage", "#3CCF6A"), ("SageSoft", "#0F2416"), ("SageDeep", "#7FE3A0"),
            ("Meter1", "#FF3B93"), ("Meter2", "#FF3B93"), ("Meter3", "#FF3B93"),
            ("GraphText", "#FF9CC4"), ("GraphSoft", "#2A0C1A"), ("ScrollThumbBrushDrag", "#C92A73"),
            ("InputEdge", "#4A4A4A"), ("InputEdgeHover", "#6A6A6A"),
            ("TooltipBg", "#212121"), ("TooltipText", "#E6E6E6"),
            ("BgGlow", "#0F0F0F"), ("BgGlowFar", "#0F0F0F"),
        })
            if (!Themed.Contains(key) || !from.ContainsKey(key)) c[key] = Palettes.Hex(hex);
        if (from.TryGetValue("AccentText", out var eyebrow)) c["EyebrowText"] = eyebrow;
        if (from.TryGetValue("Accent", out var accent)) c["FocusEdge"] = accent;
        return c;
    }

    private static void Buttons(ResourceDictionary res)
    {
        var accent = res["Accent"] is SolidColorBrush a ? a.Color : Palettes.Hex("#FF3B93");
        var black = Palettes.Hex("#000000");
        var white = Freeze(new SolidColorBrush(Palettes.Hex("#FFFFFF")));
        var fill = Freeze(new SolidColorBrush(ThemeManager.Mix(accent, black, 0.32)));
        res["PrimaryBg"] = fill;
        res["PrimaryEdge"] = fill;
        res["PrimaryHover"] = Freeze(new SolidColorBrush(ThemeManager.Mix(accent, black, 0.16)));
        res["PrimaryPressed"] = Freeze(new SolidColorBrush(ThemeManager.Mix(accent, black, 0.45)));
        res["PrimaryFg"] = white;
        res["PrimaryHoverFg"] = white;
        res["QuietFg"] = Brush("#9FF5D0");
        res["QuietEdge"] = Brush("#2E5E4E");
        res["QuietEdgeHover"] = Brush("#9FF5D0");
        res["KindLabel"] = Brush("#9FF5D0");
        res["Mint"] = Brush("#9FF5D0");
    }

    private static void Vivid(ResourceDictionary res)
    {
        string[] deep = { "#FFC51A", "#D0D0D0", "#B455FF", "#FF4B4B", "#22E86A", "#FF8A1F", "#1FD8FF" };
        for (int i = 0; i < deep.Length; i++)
        {
            var c = Palettes.Hex(deep[i]);
            res[$"Tool{i + 1}Deep"] = Freeze(new SolidColorBrush(c));
            res[$"Tool{i + 1}Soft"] = Freeze(new SolidColorBrush(ThemeManager.Mix(Palettes.Hex("#0D0D0D"), c, 0.16)));
        }
    }

    private static Color Turn(Color c, double degrees)
    {
        double r = c.R / 255.0, g = c.G / 255.0, b = c.B / 255.0, max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b)), span = max - min;
        if (span <= 0) return c;
        double hue = max == r ? (g - b) / span % 6 : max == g ? (b - r) / span + 2 : (r - g) / span + 4;
        hue = ((hue * 60 + degrees) % 360 + 360) % 360 / 60;
        double x = span * (1 - Math.Abs(hue % 2 - 1));
        var (r1, g1, b1) = (int)hue switch { 0 => (span, x, 0.0), 1 => (x, span, 0.0), 2 => (0.0, span, x), 3 => (0.0, x, span), 4 => (x, 0.0, span), _ => (span, 0.0, x) };
        return Color.FromRgb((byte)((r1 + min) * 255), (byte)((g1 + min) * 255), (byte)((b1 + min) * 255));
    }

    private static Color Bright(Color c)
    {
        double max = Math.Max(c.R, Math.Max(c.G, c.B)) / 255.0;
        if (max <= 0) return c;
        byte Channel(byte v) => (byte)(Math.Clamp(1 - (1 - v / 255.0 / max) * 1.2, 0, 1) * 255);
        return Color.FromRgb(Channel(c.R), Channel(c.G), Channel(c.B));
    }

    private static Dictionary<string, Color> Nav(IReadOnlyDictionary<string, Color> from)
    {
        var c = new Dictionary<string, Color>(from);
        if (c.TryGetValue("AccentText", out var nav)) c["NavAccent"] = c["NavSearch"] = c["NavSettings"] = nav;
        return c;
    }

    private static Dictionary<string, Color> Tune(Dictionary<string, Color> c)
    {
        if (c.TryGetValue("AccentText", out var nav))
        {
            var magenta = c["NavAccent"] = Bright(Bright(Turn(nav, -22)));
            var black = Palettes.Hex("#000000");
            c["Accent"] = c["AccentEdge"] = c["AccentText"] = c["FocusEdge"] = magenta;
            var amber = Palettes.Hex("#FFC51A");
            c["EyebrowText"] = c["PickEdge"] = amber;
            c["PickSoft"] = ThemeManager.Mix(Palettes.Hex("#0D0D0D"), amber, 0.16);
            c["Meter1"] = c["Meter2"] = c["Meter3"] = magenta;
            c["AccentHover"] = ThemeManager.Mix(magenta, Palettes.Hex("#FFFFFF"), 0.15);
            c["AccentPressed"] = c["ScrollThumbBrushDrag"] = ThemeManager.Mix(magenta, black, 0.25);
            c["AccentSoft"] = c["VioletSoft"] = ThemeManager.Mix(Palettes.Hex("#0D0D0D"), magenta, 0.18);
            c["GraphSoft"] = ThemeManager.Mix(Palettes.Hex("#0D0D0D"), magenta, 0.14);
            c["GraphText"] = ThemeManager.Mix(magenta, Palettes.Hex("#FFFFFF"), 0.3);
            c["Violet"] = magenta;
            c["NavSearch"] = Bright(Turn(nav, 40));
            c["NavSettings"] = Bright(Turn(nav, -40));
        }
        c["Sage"] = Palettes.Hex("#22E86A");
        c["SageDeep"] = Palettes.Hex("#5CFF96");
        c["SageSoft"] = Palettes.Hex("#0C2A16");
        c["Danger"] = Palettes.Hex("#FF3B3B");
        c["DangerDeep"] = Palettes.Hex("#FF7070");
        c["DangerSoft"] = Palettes.Hex("#2E0E0E");
        c["Warn"] = Palettes.Hex("#FFA81F");
        c["Gold"] = Palettes.Hex("#FFC51A");
        c["GoldDeep"] = Palettes.Hex("#FFD95C");
        c["Coral"] = Palettes.Hex("#FF5A3C");
        c["Apricot"] = Palettes.Hex("#FF9A2E");
        c["Plum"] = Palettes.Hex("#B455FF");
        c["PlumDeep"] = Palettes.Hex("#CF8CFF");
        c["CoralDeep"] = Palettes.Hex("#FF6A50");
        c["ApricotDeep"] = Palettes.Hex("#FFB25C");
        c["WarnDeep"] = Palettes.Hex("#FFC04D");
        return c;
    }

    private static ResourceDictionary Styles()
    {
        var p = ThemeManager.Resolve(ThemeManager.Current);
        var line = p.TryGetValue("LineStrong", out var l) ? l : Palettes.Hex("#4A4A4A");
        var muted = p.TryGetValue("TextMuted", out var m) ? m : Palettes.Hex("#B4B4B4");
        var inkColor = ThemeManager.Mix(line, muted, 0.45);
        var d = (ResourceDictionary)XamlReader.Parse(StylesXaml.Replace("DASHINK", inkColor.ToString()));
        d["DashInk"] = Freeze(new SolidColorBrush(inkColor));
        var rowInk = p.TryGetValue("Line", out var rl) ? ThemeManager.Mix(rl, line, 0.6) : line;
        d["Line"] = Freeze(Dotted(rowInk));
        Fonts(d);
        return d;
    }

    private static void Fonts(ResourceDictionary d)
    {
        var mono = new FontFamily("Cascadia Mono, Consolas");
        foreach (var key in new[] { "DisplayFont", "UiFont", "MonoFont", "MetricFont", "LabelFont", "RaceFont" })
            d[key] = mono;
    }

    public static void FontOnly()
    {
        var fonts = new ResourceDictionary();
        Fonts(fonts);
        Application.Current.Resources.MergedDictionaries.Add(fonts);
    }

    private static DrawingBrush Dotted(Color ink)
    {
        var group = new DrawingGroup();
        group.Children.Add(new GeometryDrawing(Brushes.Transparent, null, Geometry.Parse("M0,0 H4 V4 H0 Z")));
        group.Children.Add(new GeometryDrawing(new SolidColorBrush(ink), null, Geometry.Parse("M0,0 H2 V2 H0 Z M2,2 H4 V4 H2 Z")));
        return new DrawingBrush(group) { TileMode = TileMode.Tile, Viewport = new Rect(0, 0, 4, 4), ViewportUnits = BrushMappingMode.Absolute, Viewbox = new Rect(0, 0, 4, 4), ViewboxUnits = BrushMappingMode.Absolute };
    }

    private const string StylesXaml = """
<ResourceDictionary xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
                    xmlns:c="clr-namespace:Core.Controls;assembly=Core">
    <DrawingBrush x:Key="DashEdge" TileMode="Tile" Viewport="0,0,8,8" ViewportUnits="Absolute" Viewbox="0,0,8,8" ViewboxUnits="Absolute">
        <DrawingBrush.Drawing>
            <DrawingGroup>
                <GeometryDrawing Brush="Transparent" Geometry="M0,0 H8 V8 H0 Z" />
                <GeometryDrawing Brush="DASHINK" Geometry="M0,0 H4 V4 H0 Z M4,4 H8 V8 H4 Z" />
            </DrawingGroup>
        </DrawingBrush.Drawing>
    </DrawingBrush>
    <Style x:Key="Card" TargetType="Border">
        <Setter Property="c:Tile.Lifted" Value="False" />
        <Setter Property="Background" Value="{DynamicResource Surface}" />
        <Setter Property="BorderBrush" Value="{StaticResource DashEdge}" />
        <Setter Property="BorderThickness" Value="1" />
        <Setter Property="CornerRadius" Value="0" />
        <Setter Property="Padding" Value="15" />
    </Style>
    <Style x:Key="Inset" TargetType="Border">
        <Setter Property="Background" Value="{DynamicResource Panel}" />
        <Setter Property="BorderBrush" Value="{StaticResource DashEdge}" />
        <Setter Property="BorderThickness" Value="1" />
        <Setter Property="CornerRadius" Value="0" />
        <Setter Property="Padding" Value="10" />
    </Style>
    <Style x:Key="LiftedCard" TargetType="Border">
        <Setter Property="Background" Value="{DynamicResource LiftedBg}" />
        <Setter Property="BorderBrush" Value="{DynamicResource LineStrong}" />
        <Setter Property="BorderThickness" Value="1" />
        <Setter Property="CornerRadius" Value="0" />
        <Setter Property="Padding" Value="15" />
    </Style>
    <Style x:Key="PageTabStrip" TargetType="Border">
        <Setter Property="Background" Value="Transparent" />
        <Setter Property="BorderThickness" Value="0" />
        <Setter Property="Padding" Value="0" />
        <Setter Property="HorizontalAlignment" Value="Left" />
    </Style>
    <Style x:Key="PageTab" TargetType="RadioButton">
        <Setter Property="Foreground" Value="{DynamicResource Text}" />
        <Setter Property="FontWeight" Value="SemiBold" />
        <Setter Property="FontSize" Value="14" />
        <Setter Property="Height" Value="34" />
        <Setter Property="Margin" Value="0,0,4,0" />
        <Setter Property="Padding" Value="8,0" />
        <Setter Property="Cursor" Value="Hand" />
        <Setter Property="Template">
            <Setter.Value>
                <ControlTemplate TargetType="RadioButton">
                    <Border x:Name="Bd" Background="{DynamicResource LiftedBg}" BorderBrush="{DynamicResource LineStrong}" BorderThickness="1" Padding="{TemplateBinding Padding}">
                        <StackPanel Orientation="Horizontal" VerticalAlignment="Center">
                            <TextBlock x:Name="Open" Text="[" Foreground="{DynamicResource TextFaint}" Margin="0,0,2,0" VerticalAlignment="Center" />
                            <ContentPresenter VerticalAlignment="Center" />
                            <TextBlock x:Name="Close" Text="]" Foreground="{DynamicResource TextFaint}" Margin="2,0,0,0" VerticalAlignment="Center" />
                        </StackPanel>
                    </Border>
                    <ControlTemplate.Triggers>
                        <Trigger Property="IsMouseOver" Value="True">
                            <Setter Property="Foreground" Value="{DynamicResource Heading}" />
                            <Setter TargetName="Bd" Property="BorderBrush" Value="{DynamicResource InputEdge}" />
                        </Trigger>
                        <Trigger Property="IsChecked" Value="True">
                            <Setter TargetName="Bd" Property="Background" Value="{DynamicResource AccentSoft}" />
                            <Setter TargetName="Bd" Property="BorderBrush" Value="{DynamicResource NavAccent}" />
                            <Setter TargetName="Open" Property="Foreground" Value="{DynamicResource NavAccent}" />
                            <Setter TargetName="Close" Property="Foreground" Value="{DynamicResource NavAccent}" />
                            <Setter Property="Foreground" Value="{DynamicResource NavAccent}" />
                        </Trigger>
                        <Trigger Property="IsEnabled" Value="False">
                            <Setter Property="Opacity" Value="0.45" />
                        </Trigger>
                    </ControlTemplate.Triggers>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>
    <Style x:Key="Segmented" TargetType="Border">
        <Setter Property="Background" Value="Transparent" />
        <Setter Property="BorderBrush" Value="{DynamicResource LineStrong}" />
        <Setter Property="BorderThickness" Value="1" />
        <Setter Property="CornerRadius" Value="0" />
        <Setter Property="Padding" Value="2" />
        <Setter Property="HorizontalAlignment" Value="Left" />
    </Style>
    <Style x:Key="Segment" TargetType="RadioButton">
        <Setter Property="Foreground" Value="{DynamicResource TextMuted}" />
        <Setter Property="FontSize" Value="12" />
        <Setter Property="FontWeight" Value="SemiBold" />
        <Setter Property="Padding" Value="10,0" />
        <Setter Property="Height" Value="26" />
        <Setter Property="Margin" Value="0" />
        <Setter Property="Cursor" Value="Hand" />
        <Setter Property="Template">
            <Setter.Value>
                <ControlTemplate TargetType="RadioButton">
                    <Border x:Name="Bd" Background="Transparent" BorderBrush="{DynamicResource LineStrong}" BorderThickness="0,0,1,0" Padding="{TemplateBinding Padding}">
                        <ContentPresenter HorizontalAlignment="Center" VerticalAlignment="Center" />
                    </Border>
                    <ControlTemplate.Triggers>
                        <Trigger Property="IsMouseOver" Value="True">
                            <Setter TargetName="Bd" Property="Background" Value="{DynamicResource Hover}" />
                            <Setter Property="Foreground" Value="{DynamicResource Heading}" />
                        </Trigger>
                        <Trigger Property="IsChecked" Value="True">
                            <Setter TargetName="Bd" Property="Background" Value="{DynamicResource Accent}" />
                            <Setter Property="Foreground" Value="{DynamicResource OnAccent}" />
                        </Trigger>
                        <Trigger Property="IsEnabled" Value="False">
                            <Setter Property="Opacity" Value="0.45" />
                        </Trigger>
                    </ControlTemplate.Triggers>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>
</ResourceDictionary>
""";
}
