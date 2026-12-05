using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Core.Config;
using Core.Controls;
using Core.Plugins;
using Core.Plugins.BuiltIn;
using Core.Services;
using Core.SimRacing.Hud;
using Core.SimRacing.Race;
using Core.Theme;
using Core.Views.Pages;

namespace Core.Views;

internal static class WhatsNewSpotlight
{
    public const string Id = "overlay-styles";
    private const double CardWidth = 1000, CardHeight = 660, Side = 21, CellWidth = 400, CellGap = 22, Hz = 24;

    public static bool Due(AppServices app) =>
        AppIdentity.IsVelocita && !AppIdentity.SimHub && app.Config.SimRacing.Hud.ShowPage
        && !app.Config.Ui.SpotlightsSeen.Contains(Id, StringComparer.OrdinalIgnoreCase)
        && app.Plugins.Find(PluginIds.SimRacing) is SimRacingPlugin { Hud: not null };

    private static Action<int>? _showSlide;

    internal static void ShowSlide(int index) => _showSlide?.Invoke(index);

    private static readonly (string Caption, string Kind, double W, double H, (string Key, string Value)[] Options)[] Examples =
    {
        ("Relative: closing fast bars, class-colored names", "relative", 448, 300, new[] { ("closingFast", "true"), ("classNames", "true"), ("numLook", "classText") }),
        ("Relative: class rows, plate numbers, dotted lines", "relative", 448, 300, new[] { ("classRows", "true"), ("numLook", "class"), ("rowLines", "dotted") }),
        ("Inputs: horseshoe tach, formula lights, tube pedals", "inputs", 472, 112, new[] { ("tach", "horseshoe"), ("lights", "f1"), ("wheel", "formula"), ("pedalLook", "tubes"), ("ghost", "true") }),
        ("Inputs: rainbow RPM bar, no clutch", "inputs", 436, 112, new[] { ("show", "throttle,brake,steering,gear,speed,rpm,trace"), ("tach", "dial"), ("lights", "rainbow") }),
    };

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
            ("100+ new ways to style your overlay", $"New in {AppIdentity.Name} {version}"),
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

        var clock = new Clock(app);
        var grid = new Grid { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 14, 0, 14) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(CellWidth) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(CellGap) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(CellWidth) });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        for (int i = 0; i < Examples.Length; i++)
        {
            var (caption, kind, w, h, options) = Examples[i];
            var config = new HudWidgetConfig { Id = "spotlight-" + i, Kind = kind, W = w, H = h };
            foreach (var (key, value) in options) config.Options[key] = value;
            var live = new LiveWidget(config, CellWidth / w);
            clock.Frames += (host, race, pixels) => live.Render(host, race, pixels);
            var cell = new StackPanel { Margin = new Thickness(0, 0, 0, i < 2 ? 12 : 0), Children =
            {
                new TextBlock { Text = caption, Style = Ui.Res<Style>("Eyebrow"), Margin = new Thickness(0, 0, 0, 6) },
                live.Image,
            } };
            Grid.SetColumn(cell, i % 2 * 2);
            Grid.SetRow(cell, i / 2);
            grid.Children.Add(cell);
        }
        var widgets = Inset(grid);
        var styles = new StackPanel { Children = { widgets, Points(
            ("I.Plus", "100+ new options to make every widget your own"),
            ("I.Palette", "A Style section in every widget: colors, borders, fonts, motion and color rules"),
            ("I.Sliders", "New looks for the RPM gauge, relative, standings, tires, maps and radar"),
            ("I.Layers", "All of it works in the widget creator too: every part keeps its own new options")) } };

        var notes = Inset(ChangelogDialog.Notes(app.Updates, app.Updates.UpdatedFrom, justUpdated: true));
        notes.VerticalAlignment = VerticalAlignment.Stretch;

        var pages = new FrameworkElement[] { styles, notes };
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
            next.Content = at < pages.Length - 1 ? "Next" : $"Continue to {AppIdentity.Name}";
            clock.Active = at == 0;
            Motion.FadeIn(pages[at]);
            next.Focus();
        }
        back.Click += (_, _) => { if (at > 0) Go(at - 1); };
        next.Click += (_, _) => { if (at < pages.Length - 1) Go(at + 1); else window.CloseModal(true); };

        card.Loaded += (_, _) => clock.Start(card);
        card.Unloaded += (_, _) => clock.Stop();
        var shown = window.ShowModal(card);
        Go(0);
        _showSlide = Go;
        await shown;
        _showSlide = null;
        clock.Stop();
    }

    private static Tile Inset(FrameworkElement child) =>
        new() { Style = Ui.Res<Style>("Inset"), Padding = new Thickness(0), ClipToBounds = true, Margin = new Thickness(Side, 0, Side, 0), Child = child };

    private static FrameworkElement Points(params (string Icon, string Text)[] items)
    {
        var points = new System.Windows.Controls.Primitives.UniformGrid { Columns = items.Length, Margin = new Thickness(Side, 16, Side, 4) };
        foreach (var (icon, text) in items)
        {
            var line = Ui.IconText(icon, new TextBlock { Text = text, Style = Ui.Res<Style>("Muted"), TextWrapping = TextWrapping.Wrap }, "AccentText");
            ((TextBlock)line.Children[1]).SetResourceReference(TextBlock.ForegroundProperty, "TextMuted");
            line.Margin = new Thickness(0, 0, 14, 0);
            line.VerticalAlignment = VerticalAlignment.Top;
            points.Children.Add(line);
        }
        return points;
    }

    private sealed class LiveWidget
    {
        private readonly HudWidgetConfig _widget;
        private readonly HudPainter _painter = new();
        private readonly double _scale;
        private System.Drawing.Bitmap? _bitmap;
        private WriteableBitmap? _target;
        public Image Image { get; } = new() { Stretch = Stretch.None, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };

        public LiveWidget(HudWidgetConfig widget, double scale)
        {
            _widget = widget;
            _scale = scale;
            RenderOptions.SetBitmapScalingMode(Image, BitmapScalingMode.NearestNeighbor);
        }

        public void Render(HudHost host, RaceState race, double pixels)
        {
            host.RenderPreview(_widget, race, _painter, (float)(_scale * pixels), ref _bitmap);
            var b = _bitmap!;
            if (_target is null || _target.PixelWidth != b.Width || _target.PixelHeight != b.Height)
            {
                _target = new WriteableBitmap(b.Width, b.Height, 96 * pixels, 96 * pixels, PixelFormats.Pbgra32, null);
                Image.Source = _target;
            }
            var data = b.LockBits(new System.Drawing.Rectangle(0, 0, b.Width, b.Height), System.Drawing.Imaging.ImageLockMode.ReadOnly, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
            try { _target.WritePixels(new Int32Rect(0, 0, b.Width, b.Height), data.Scan0, data.Stride * b.Height, data.Stride); }
            finally { b.UnlockBits(data); }
            Image.Width = b.Width / pixels;
            Image.Height = b.Height / pixels;
        }
    }

    private sealed class Clock
    {
        private readonly AppServices _app;
        private readonly System.Windows.Threading.DispatcherTimer _timer = new(System.Windows.Threading.DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(1000 / Hz) };
        private PreviewSource? _preview;
        private double _pixels = 1;

        public bool Active { get; set; } = true;
        public event Action<HudHost, RaceState, double>? Frames;

        public Clock(AppServices app)
        {
            _app = app;
            _timer.Tick += (_, _) => Frame();
        }

        private HudHost? Host => _app.Plugins.Find(PluginIds.SimRacing) is SimRacingPlugin { Hud: { } hud } ? hud : null;

        public void Start(Visual root)
        {
            _preview ??= new PreviewSource(() => _app.Config.SimRacing.Hud);
            if (PresentationSource.FromVisual(root)?.CompositionTarget is { } target) _pixels = target.TransformToDevice.M11;
            Frame();
            _timer.Start();
        }

        public void Stop() => _timer.Stop();

        private void Frame()
        {
            if (Host is not { } host || _preview is null) return;
            try
            {
                _preview.Advance(null);
                if (Active) Frames?.Invoke(host, _preview.Race, _pixels);
            }
            catch (Exception ex)
            {
                _timer.Stop();
                App.LogError(ex);
            }
        }
    }
}
