using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Core.Controls;
using Core.Grr;
using Core.Services;
using Core.SimRacing.Race;
using Core.Theme;

namespace Core.Views;

internal sealed partial class SetupScreen : UserControl
{
    private readonly AppServices _app;
    private readonly bool _firstRun;
    private readonly Action _done;
    private readonly Action<string>? _open;
    private bool _welcome;
    private readonly Border _host = new();
    private StartupState? _startup;
    private SetupModelPicker? _models;
    private TextBlock? _finishText;

    private const double PanelWidth = 340, FootHeight = 72, MarkHeight = 112, MarkTop = 150, WordHeight = 33;

    public SetupScreen(AppServices app, bool firstRun, Action done, Action<string>? open = null, bool welcome = false)
    {
        _app = app;
        _firstRun = firstRun;
        _done = done;
        _open = open;
        _welcome = welcome;
        Content = new Grid { Children = { new TopographyBackdrop(), _host } };
        Loaded += (_, _) => { Unsubscribe(); ThemeManager.Changed += Build; };
        Unloaded += (_, _) => Unsubscribe();
        Build();
        _ = LoadStartupAsync();
    }

    private void Unsubscribe() => ThemeManager.Changed -= Build;

    private void Build()
    {
        Background = Ui.Res<Brush>("WindowBg");
        var body = new Grid { LayoutTransform = new ScaleTransform(1 / WindowScale.Base, 1 / WindowScale.Base) };
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = _welcome ? new GridLength(0) : new GridLength(PanelWidth) });
        body.ColumnDefinitions.Add(new ColumnDefinition());
        body.RowDefinitions.Add(new RowDefinition());
        body.RowDefinitions.Add(new RowDefinition { Height = new GridLength(FootHeight) });
        if (!_welcome)
        {
            var panel = BrandPanel();
            Grid.SetRowSpan(panel, 2);
            body.Children.Add(panel);
        }
        var main = _welcome ? WelcomeMain() : AppIdentity.IsGraphica ? GraphicaMain() : AppIdentity.IsVelocita ? VelocitaMain() : TecnicaMain();
        Grid.SetColumn(main, 1);
        body.Children.Add(main);
        var foot = _welcome ? WelcomeFooter() : Footer();
        Grid.SetColumn(foot, 1);
        Grid.SetRow(foot, 1);
        body.Children.Add(foot);
        _host.Child = body;
    }

    private static Color ColorOf(string key) => Ui.Res<Brush>(key) is SolidColorBrush brush ? brush.Color : Colors.Transparent;

    private static Brush Faded(string key, double opacity)
    {
        var brush = new SolidColorBrush(ColorOf(key)) { Opacity = opacity };
        brush.Freeze();
        return brush;
    }

    private static Color Blend(Color a, Color b, double share) => Color.FromArgb(255,
        (byte)Math.Round(a.R * share + b.R * (1 - share)), (byte)Math.Round(a.G * share + b.G * (1 - share)), (byte)Math.Round(a.B * share + b.B * (1 - share)));

    private FrameworkElement BrandPanel()
    {
        var top = new StackPanel { Margin = new Thickness(0, MarkTop, 0, 0), HorizontalAlignment = HorizontalAlignment.Stretch };
        var mark = new BrandMark { Trimmed = true, Height = MarkHeight, HorizontalAlignment = HorizontalAlignment.Center };
        mark.SetResourceReference(BrandMark.ForegroundProperty, "LogoFg");
        mark.SetResourceReference(BrandMark.AccentProperty, "LogoAccent");
        top.Children.Add(mark);
        var word = new WordmarkText();
        Ui.FitWordmark(word, WordHeight);
        word.HorizontalAlignment = HorizontalAlignment.Center;
        word.Margin = new Thickness(0, 22, 0, 0);
        top.Children.Add(word);
        top.Children.Add(new DividerLine { Margin = new Thickness(0, 8, 0, 0) });

        var bottom = new StackPanel();
        if (AppIdentity.IsTecnica && _app.IsAdmin)
        {
            var shield = new Icon { Data = Ui.Res<Geometry>("I.Shield"), Width = 15, Height = 15, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 7, 0) };
            shield.SetResourceReference(Control.ForegroundProperty, "AccentText");
            var admin = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 10), Children = { shield, Label("Runs as administrator", 12, "AccentText", FontWeights.SemiBold) } };
            bottom.Children.Add(admin);
        }
        bottom.Children.Add(Label("Version " + UpdateService.Show(UpdateService.Current), 12, "TextFaint"));
        DockPanel.SetDock(bottom, Dock.Bottom);

        var face = new Border
        {
            Padding = new Thickness(36, 48, 36, 48), BorderThickness = new Thickness(0, 0, Hairline.Width, 0),
            Background = new LinearGradientBrush(Blend(ColorOf("AccentSoft"), ColorOf("Bg"), 0.6), ColorOf("SurfaceAlt"), 90),
            Child = new DockPanel { LastChildFill = true, Children = { bottom, top } },
        };
        face.SetResourceReference(Border.BorderBrushProperty, "Line");
        return face;
    }

    private FrameworkElement Footer()
    {
        bool graphica = AppIdentity.IsGraphica;
        var foot = new DockPanel { LastChildFill = false };
        var face = new Border
        {
            Child = foot, BorderThickness = new Thickness(0, Hairline.Width, 0, 0), Padding = new Thickness(graphica ? 32 : 40, 0, graphica ? 32 : 40, 0),
            Background = Faded("SurfaceAlt", 0.82),
        };
        face.SetResourceReference(Border.BorderBrushProperty, "Line");
        _finishText = new TextBlock { FontSize = 14.5, FontWeight = FontWeights.Bold, VerticalAlignment = VerticalAlignment.Center };
        var finish = new Button
        {
            Style = Ui.Res<Style>("PrimaryButton"), Content = _finishText, IsDefault = true, Height = 36, MinWidth = 0,
            Padding = new Thickness(40, 0, 40, 0), VerticalAlignment = VerticalAlignment.Center,
        };
        finish.Click += (_, _) =>
        {
            _models?.DownloadPicked();
            if (_firstRun) ShowWelcome();
            else _done();
        };
        DockPanel.SetDock(finish, Dock.Right);
        foot.Children.Add(finish);
        if (graphica && _models is not null)
        {
            var all = _models.AllButton;
            if (all.Parent is Panel old) old.Children.Remove(all);
            all.VerticalAlignment = VerticalAlignment.Center;
            DockPanel.SetDock(all, Dock.Left);
            foot.Children.Add(all);
        }
        else if (!graphica)
        {
            var note = Label("Everything here can be changed later in Settings.", 12.5, "TextMuted");
            note.VerticalAlignment = VerticalAlignment.Center;
            DockPanel.SetDock(note, Dock.Left);
            foot.Children.Add(note);
        }
        FinishLabel();
        return face;
    }

    private void FinishLabel()
    {
        if (_finishText is null) return;
        _finishText.Text = !_firstRun ? "Done" : _models is { HasPicks: true } ? "Download and get started" : "Get started";
        System.Windows.Automation.AutomationProperties.SetName((DependencyObject)_finishText.Parent ?? _finishText, _finishText.Text);
    }

    private static TextBlock Label(string text, double size, string brush, FontWeight? weight = null)
    {
        var block = new TextBlock { Text = text, FontSize = size, FontWeight = weight ?? FontWeights.Normal, TextWrapping = TextWrapping.Wrap };
        block.SetResourceReference(TextBlock.ForegroundProperty, brush);
        return block;
    }

    private static TextBlock Heading(string text, double size = 16) => Label(text, size, "Heading", FontWeights.SemiBold);

    private FrameworkElement TecnicaMain()
    {
        var start = new StackPanel();
        start.Children.Add(Spaced(Heading("Start"), 14));
        start.Children.Add(Spaced(InstallFolder(well: true), 10));
        foreach (var option in StartOptions(brief: false))
            start.Children.Add(Spaced(Option(option, new Thickness(14, 11, 14, 11), 14, top: false), 10));
        ((FrameworkElement)start.Children[^1]).Margin = new Thickness(0);
        var hardware = new StackPanel { Margin = new Thickness(0, 30, 0, 0) };
        hardware.Children.Add(Spaced(Heading("Hardware"), 14));
        hardware.Children.Add(HardwareCard());
        return new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(72, 40, 72, 40), Children = { start, hardware } };
    }

    private FrameworkElement VelocitaMain()
    {
        var start = new StackPanel();
        start.Children.Add(Spaced(Heading("Start"), 14));
        start.Children.Add(Spaced(InstallFolder(well: false), 10));
        start.Children.Add(Columns(StartOptions(brief: true).Select(o => Option(o, new Thickness(14, 11, 14, 11), 14, top: true)), 3, 10));

        var pages = new StackPanel { Margin = new Thickness(0, 28, 0, 0) };
        var count = Label("", 12, "TextFaint");
        count.VerticalAlignment = VerticalAlignment.Bottom;
        count.Margin = new Thickness(12, 0, 0, 2);
        var options = PageOptions();
        void Count() => count.Text = RaceFormat.Count(options.Count(o => o.On()), "page") + " in the title bar";
        foreach (var option in options)
        {
            var change = option.Changed;
            option.Changed = on => { change(on); Count(); };
        }
        Count();
        pages.Children.Add(Spaced(new StackPanel { Orientation = Orientation.Horizontal, Children = { Heading("Pages"), count } }, 14));
        pages.Children.Add(Columns(options.Select(o => Option(o, new Thickness(14, 12, 14, 12), 14, top: true)), 2, 10));
        return new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(56, 36, 56, 36), Children = { start, pages } };
    }

    private FrameworkElement GraphicaMain()
    {
        if (_models is null)
        {
            _models = new SetupModelPicker(_app);
            _models.PicksChanged += FinishLabel;
        }
        else if (_models.Parent is Panel old) old.Children.Remove(_models);
        var main = new DockPanel { LastChildFill = true, Margin = new Thickness(32, 36, 32, 18) };
        var start = new StackPanel();
        start.Children.Add(Spaced(Heading("Start"), 12));
        start.Children.Add(Spaced(InstallFolder(well: false, compact: true), 8));
        start.Children.Add(Columns(StartOptions(brief: true).Select(o => Option(o, new Thickness(12, 9, 12, 9), 13.5, top: true)), 3, 8));
        var head = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 22, 0, 12) };
        head.Children.Add(Heading("3D car models", 20));
        var caption = Label("Tick the cars you paint. You can get the rest later.", 12.5, "TextMuted");
        caption.Margin = new Thickness(14, 0, 0, 2);
        caption.VerticalAlignment = VerticalAlignment.Bottom;
        head.Children.Add(caption);
        start.Children.Add(head);
        DockPanel.SetDock(start, Dock.Top);
        main.Children.Add(start);
        main.Children.Add(_models);
        return main;
    }

    private static FrameworkElement Spaced(FrameworkElement element, double below)
    {
        element.Margin = new Thickness(0, 0, 0, below);
        return element;
    }

    private static Grid Columns(IEnumerable<FrameworkElement> items, int columns, double gap)
    {
        var grid = new Grid();
        var list = items.ToList();
        for (int c = 0; c < columns; c++)
        {
            if (c > 0) grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(gap) });
            grid.ColumnDefinitions.Add(new ColumnDefinition());
        }
        int rows = (list.Count + columns - 1) / columns;
        for (int r = 0; r < rows; r++)
        {
            if (r > 0) grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(gap) });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        }
        for (int i = 0; i < list.Count; i++)
        {
            Grid.SetColumn(list[i], i % columns * 2);
            Grid.SetRow(list[i], i / columns * 2);
            grid.Children.Add(list[i]);
        }
        return grid;
    }

    private sealed class Choice(string title, string caption, Func<bool> on, bool enabled, Action<bool> changed)
    {
        public string Title { get; } = title;
        public string Caption { get; } = caption;
        public Func<bool> On { get; } = on;
        public bool Enabled { get; } = enabled;
        public Action<bool> Changed { get; set; } = changed;
    }

    private List<Choice> StartOptions(bool brief)
    {
        var u = _app.Config.Ui;
        string name = AppIdentity.Name;
        return
        [
            new("Start with Windows", _app.Demo ? "Not in demo mode." : brief ? "Opens when you sign in." : $"{name} opens when you sign in.",
                () => _startup?.Enabled == true, !_app.Demo && _startup is not null, on => _ = SetStartupAsync(on)),
            new("Start in background", "Opens in the tray.", () => u.StartMinimized, true, on => { u.StartMinimized = on; _app.Save(); }),
            new("Close in background", brief ? "Close hides it to the tray." : $"The close button hides {name} to the tray.", () => u.CloseToTray, true, on => { u.CloseToTray = on; _app.Save(); }),
        ];
    }

    private List<Choice> PageOptions()
    {
        var grr = _app.Config.Grr;
        var sim = _app.Config.SimRacing;
        var stats = _app.Config.SessionStats;
        Action<bool> Set(Action<bool> apply) => on =>
        {
            apply(on);
            _app.Save();
            _app.Plugins.RaiseChanged();
        };
        return
        [
            new("iRacing Overlay", "Widgets drawn over iRacing: standings, relative, fuel, inputs and more.", () => sim.Hud.ShowPage, true, Set(on => sim.Hud.ShowPage = on)),
            new("Session Stats", "Your laps, sessions and pace from iRacing.", () => stats.ShowPage, true, Set(on => stats.ShowPage = on)),
            new("Setup Manager", "Your car setups by car: find, rename, import and share them.", () => sim.Setups.ShowPage, true, Set(on => sim.Setups.ShowPage = on)),
            new("iRacing Controller", "Every iRacing setting explained, keybinds, a health check and backups.", () => sim.IracingController.ShowPage, true, Set(on => sim.IracingController.ShowPage = on)),
            new("Sim Racing Tools", "FOV calculator and companion apps.", () => sim.ShowPage, true, Set(on => sim.ShowPage = on)),
            new("GRR League", "Your league’s next race, standings, results and schedule.", () => grr.ShowPage, true, Set(on => grr.ShowPage = on)),
        ];
    }

    private static Border Option(Choice choice, Thickness padding, double titleSize, bool top)
    {
        bool on = choice.On();
        bool enabled = choice.Enabled;
        var lamp = new Lamp { VerticalAlignment = top ? VerticalAlignment.Top : VerticalAlignment.Center, Margin = new Thickness(0, top ? 1 : 0, 12, 0) };
        DockPanel.SetDock(lamp, Dock.Left);
        var title = Label(choice.Title, titleSize, "Heading", FontWeights.SemiBold);
        title.TextWrapping = TextWrapping.NoWrap;
        title.TextTrimming = TextTrimming.CharacterEllipsis;
        TextFit.TipWhenTrimmed(title);
        var caption = Label(choice.Caption, 12, "TextMuted");
        caption.Margin = new Thickness(0, 2, 0, 0);
        var text = new StackPanel { VerticalAlignment = top ? VerticalAlignment.Top : VerticalAlignment.Center, Children = { title, caption } };
        var tile = new Border
        {
            Child = new DockPanel { LastChildFill = true, Children = { lamp, text } }, Padding = padding, BorderThickness = new Thickness(Hairline.Width),
            Focusable = enabled, FocusVisualStyle = Ui.Res<Style>("FocusRing"), Cursor = enabled ? Cursors.Hand : null,
        };
        tile.SetResourceReference(Border.BackgroundProperty, "SurfaceAlt");
        tile.SetResourceReference(Border.CornerRadiusProperty, "R.Control");
        System.Windows.Automation.AutomationProperties.SetName(tile, choice.Title);
        void Apply()
        {
            tile.SetResourceReference(Border.BorderBrushProperty, enabled && tile.IsMouseOver ? "LineStrong" : "Line");
            lamp.On = on && enabled;
            lamp.Hot = enabled && tile.IsMouseOver;
            text.Opacity = enabled ? 1 : 0.45;
            System.Windows.Automation.AutomationProperties.SetItemStatus(tile, on ? "On" : "Off");
        }
        void Flip()
        {
            on = !on;
            Apply();
            choice.Changed(on);
        }
        Apply();
        tile.MouseEnter += (_, _) => Apply();
        tile.MouseLeave += (_, _) => Apply();
        tile.MouseLeftButtonUp += (_, e) =>
        {
            if (!enabled || e.Handled) return;
            e.Handled = true;
            Flip();
        };
        tile.KeyDown += (_, e) =>
        {
            if (!enabled || e.Key is not (Key.Space or Key.Enter)) return;
            e.Handled = true;
            Flip();
        };
        return tile;
    }

    private static Border IconWell(string icon, double size, string ink)
    {
        var glyph = new Icon { Data = Ui.Res<Geometry>(icon), Width = size / 2, Height = size / 2, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        glyph.SetResourceReference(Control.ForegroundProperty, ink);
        var well = new Border { Width = size, Height = size, BorderThickness = new Thickness(Hairline.Width), Child = glyph, VerticalAlignment = VerticalAlignment.Center };
        well.SetResourceReference(Border.CornerRadiusProperty, "R.Control");
        return well;
    }

    private FrameworkElement HardwareCard()
    {
        var state = _app.Hardware.PawnIoState;
        bool installed = state == Hardware.PawnIoState.Installed;
        var well = IconWell("I.Cpu", 36, "TextMuted");
        well.SetResourceReference(Border.BackgroundProperty, "TileRaised");
        well.SetResourceReference(Border.BorderBrushProperty, "Line");
        well.Margin = new Thickness(0, 0, 12, 0);
        DockPanel.SetDock(well, Dock.Left);
        var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        text.Children.Add(Label("Hardware driver", 14, "Heading", FontWeights.SemiBold));
        var caption = Label(installed ? "PawnIO is installed." : "PawnIO is needed for fan control and some temperatures.", 12, "TextMuted");
        caption.Margin = new Thickness(0, 2, 0, 0);
        text.Children.Add(caption);
        FrameworkElement trailing;
        if (installed) trailing = Status("Installed", "Sage");
        else
        {
            var install = GhostButton("Install PawnIO");
            install.Click += (_, _) => Core.Views.Pages.SettingsPage.InstallPawnIo(_app, install);
            trailing = install;
        }
        trailing.VerticalAlignment = VerticalAlignment.Center;
        trailing.Margin = new Thickness(12, 0, 0, 0);
        DockPanel.SetDock(trailing, Dock.Right);
        var row = new DockPanel { LastChildFill = true, Margin = new Thickness(14, 11, 14, 11), Children = { well, trailing, text } };

        var list = new StackPanel();
        var eyebrow = Ui.SubHeader("What works right away", true);
        eyebrow.FontSize = 12;
        eyebrow.Margin = new Thickness(0, 0, 0, 8);
        list.Children.Add(eyebrow);
        foreach (var (name, ready) in new[] { ("Displays, window placement and audio", true), ("Fan control", installed), ("Some temperatures", installed) })
        {
            var line = new DockPanel { LastChildFill = true, Margin = new Thickness(0, list.Children.Count > 1 ? 8 : 0, 0, 0) };
            var status = Status(ready ? "Ready" : "Needs PawnIO", ready ? "Sage" : "Warn");
            DockPanel.SetDock(status, Dock.Right);
            line.Children.Add(status);
            line.Children.Add(Label(name, 13.5, "Text"));
            list.Children.Add(line);
        }
        var lower = new Border { Child = list, Padding = new Thickness(16, 12, 16, 14), BorderThickness = new Thickness(0, Hairline.Width, 0, 0) };
        lower.SetResourceReference(Border.BackgroundProperty, "Panel");
        lower.SetResourceReference(Border.BorderBrushProperty, "Line");

        var card = new Border { BorderThickness = new Thickness(Hairline.Width), ClipToBounds = true, Child = new StackPanel { Children = { row, lower } } };
        card.SetResourceReference(Border.BackgroundProperty, "SurfaceAlt");
        card.SetResourceReference(Border.BorderBrushProperty, "Line");
        card.SetResourceReference(Border.CornerRadiusProperty, "R.Control");
        return card;
    }

    private static FrameworkElement Status(string text, string tone)
    {
        var dot = new System.Windows.Shapes.Ellipse { Width = 8, Height = 8, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 7, 0) };
        dot.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, tone);
        var label = Label(text, 12, tone + "Deep", FontWeights.SemiBold);
        label.VerticalAlignment = VerticalAlignment.Center;
        return new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Children = { dot, label } };
    }

    internal static Button GhostButton(string text)
    {
        var button = new Button
        {
            Style = Ui.Res<Style>("GhostButton"), Height = 28, Padding = new Thickness(14, 0, 14, 0),
            Content = new TextBlock { Text = text, FontSize = 12.5, FontWeight = FontWeights.SemiBold },
        };
        System.Windows.Automation.AutomationProperties.SetName(button, text);
        return button;
    }

    private FrameworkElement InstallFolder(bool well, bool compact = false)
    {
        string? exe = Environment.ProcessPath;
        string here = exe is null ? "" : Path.GetDirectoryName(exe) ?? "";
        bool canMove = !_app.Demo && exe is not null && UpdateService.CanSelfInstall;
        var path = Label(_app.Demo ? "Not in demo mode." : here, 12, "Text");
        path.TextWrapping = TextWrapping.NoWrap;
        path.TextTrimming = TextTrimming.CharacterEllipsis;
        path.Margin = new Thickness(0, 2, 0, 0);
        TextFit.TipWhenTrimmed(path);
        var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { Label("Install folder", compact ? 13.5 : 14, "Heading", FontWeights.SemiBold), path } };
        var move = GhostButton("Move…");
        move.IsEnabled = canMove;
        move.VerticalAlignment = VerticalAlignment.Center;
        move.Margin = new Thickness(12, 0, 0, 0);
        move.Click += async (_, _) => await MoveAsync(move, exe);
        DockPanel.SetDock(move, Dock.Right);
        FrameworkElement icon;
        if (well)
        {
            var box = IconWell("I.Folder", 36, "AccentText");
            box.Background = Faded("Bg", 0.25);
            box.BorderBrush = Faded("Accent", 0.35);
            icon = box;
        }
        else icon = new Icon { Data = Ui.Res<Geometry>("I.Folder"), Width = compact ? 16 : 18, Height = compact ? 16 : 18, VerticalAlignment = VerticalAlignment.Center };
        if (icon is Icon plain) plain.SetResourceReference(Control.ForegroundProperty, "AccentText");
        icon.Margin = new Thickness(0, 0, well ? 12 : 10, 0);
        DockPanel.SetDock(icon, Dock.Left);
        var face = new Border
        {
            Child = new DockPanel { LastChildFill = true, Children = { icon, move, text } }, BorderThickness = new Thickness(Hairline.Width),
            Padding = compact ? new Thickness(14, 7, 8, 7) : new Thickness(14, 11, 14, 11), Cursor = canMove ? Cursors.Hand : null,
        };
        face.SetResourceReference(Border.CornerRadiusProperty, "R.Control");
        face.SetResourceReference(Border.BackgroundProperty, "AccentSoft");
        face.SetResourceReference(Border.BorderBrushProperty, "Accent");
        System.Windows.Automation.AutomationProperties.SetName(face, "Install folder");
        face.MouseLeftButtonUp += (_, e) =>
        {
            if (!move.IsEnabled || e.OriginalSource is DependencyObject source && move.IsAncestorOf(source)) return;
            e.Handled = true;
            move.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent, move));
        };
        return face;
    }

    private async Task MoveAsync(Button move, string? exe)
    {
        if (exe is null || !External.Allowed("folder dialog")) return;
        var dialog = new Microsoft.Win32.OpenFolderDialog { Title = $"Where to install {AppIdentity.Name}", InitialDirectory = Path.GetDirectoryName(AppHome.Folder) };
        if (dialog.ShowDialog() != true) return;
        string folder = AppHome.InstallFolderFor(dialog.FolderName);
        if (AppHome.PassesThrough(folder))
        {
            _app.Notify("Pick another folder", "Downloads and temporary folders get cleaned up.", NoticeKind.Warning);
            return;
        }
        if (!External.Allowed($"move {AppIdentity.Name}")) return;
        move.IsEnabled = false;
        move.Content = new TextBlock { Text = "Moving…", FontSize = 12.5, FontWeight = FontWeights.SemiBold };
        string? target = null, failure = null;
        await Task.Run(() =>
        {
            try { target = AppHome.Move(folder); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { failure = ex.Message; }
        });
        if (target is null)
        {
            _app.Notify($"Couldn't move {AppIdentity.Name}", failure ?? "", NoticeKind.Warning);
            move.Content = new TextBlock { Text = "Move…", FontSize = 12.5, FontWeight = FontWeights.SemiBold };
            move.IsEnabled = true;
            return;
        }
        _app.Save();
        await AppHome.OpenMoved(target, exe);
    }

    private async Task LoadStartupAsync()
    {
        if (_app.Demo) return;
        try { _startup = await Task.Run(StartupManager.State); }
        catch { _startup = null; }
        Build();
    }

    private async Task SetStartupAsync(bool on)
    {
        if (_app.Demo) return;
        try
        {
            await Task.Run(() => StartupManager.SetEnabled(on));
            _startup = await Task.Run(StartupManager.State);
        }
        catch (Exception ex)
        {
            _app.Notify("Couldn't change start with Windows", ex.Message, NoticeKind.Warning);
        }
        Build();
    }
}
