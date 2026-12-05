using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Core.Controls;
using Core.Theme;

namespace Core.Views;

internal sealed partial class SetupScreen
{
    private sealed record WelcomePage(string Key, string Text);

    private sealed record WelcomeTip(string Title, string Text);

    private sealed record WelcomeStep(string Title, string Text);

    private const double CardTitleSize = 20, CardTextSize = 16.5, TipTitleSize = 18, TipTextSize = 16, SectionSize = 22;
    private const double PagesShare = 0.56;

    private void ShowWelcome()
    {
        _welcome = true;
        Build();
        Motion.Enter(_host, distance: 10, durationMs: 260);
    }

    private void ShowSetupAgain()
    {
        _welcome = false;
        Build();
        Motion.Enter(_host, distance: 10, durationMs: 260);
    }

    private FrameworkElement WelcomeMain()
    {
        var body = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(88, 16, 88, 16), MaxWidth = 1400 };
        var title = Label($"Welcome to {AppIdentity.Name}", 42, "Heading", FontWeights.SemiBold);
        TerminalFx.SetTypes(title, true);
        body.Children.Add(title);
        var lead = Label(AppIdentity.Pick(
            "Your screens, windows, fans and hardware.",
            "Overlays, stats and tools for iRacing.",
            "Paint your iRacing cars, flat or in 3D."), 19, "TextMuted");
        lead.Margin = new Thickness(0, 10, 0, AppIdentity.IsVelocita ? 14 : 24);
        body.Children.Add(lead);

        if (AppIdentity.IsGraphica)
        {
            body.Children.Add(Spaced(Heading("How painting works", SectionSize), 12));
            body.Children.Add(Columns(GraphicaSteps().Select((s, i) => StepCard(i + 1, s)), 2, 14));
        }
        else if (AppIdentity.IsVelocita)
        {
            var pages = new StackPanel();
            pages.Children.Add(Spaced(Heading("Your pages", SectionSize), 10));
            pages.Children.Add(Columns(WelcomePages().Select(p => PageCard(p.Page, p.Title, compact: true)), 2, 14));
            var list = new IracingSetupList(_app, big: true);
            var done = Label(list.Summary, 15, "TextMuted");
            done.VerticalAlignment = VerticalAlignment.Bottom;
            done.Margin = new Thickness(12, 0, 0, 3);
            list.Changed += () => done.Text = list.Summary;
            var setup = new StackPanel();
            setup.Children.Add(Spaced(new StackPanel { Orientation = Orientation.Horizontal, Children = { Heading("Set up iRacing", SectionSize), done } }, 10));
            setup.Children.Add(Card(list, "SurfaceAlt", 10));
            var row = new Grid();
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(PagesShare, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(24) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1 - PagesShare, GridUnitType.Star) });
            Grid.SetColumn(setup, 2);
            row.Children.Add(pages);
            row.Children.Add(setup);
            body.Children.Add(row);
        }
        else
        {
            var pages = WelcomePages();
            body.Children.Add(Spaced(Heading("Your pages", SectionSize), 12));
            body.Children.Add(Columns(pages.Select(p => PageCard(p.Page, p.Title)), pages.Count >= 5 ? 3 : 2, 14));
        }

        var tips = new StackPanel { Margin = new Thickness(0, AppIdentity.IsVelocita ? 16 : 24, 0, 0) };
        tips.Children.Add(Spaced(Heading("Good to know", SectionSize), AppIdentity.IsVelocita ? 10 : 12));
        tips.Children.Add(Columns(WelcomeTips().Select(t => TipCard(t, AppIdentity.IsVelocita ? 8 : 12)), 3, 14));
        body.Children.Add(tips);

        return new ScrollViewer
        {
            Content = body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Focusable = false,
        };
    }

    private FrameworkElement WelcomeFooter()
    {
        var foot = new DockPanel { LastChildFill = false };
        var face = new Border
        {
            Child = foot, BorderThickness = new Thickness(0, Hairline.Width, 0, 0), Padding = new Thickness(88, 0, 88, 0),
            Background = Faded("SurfaceAlt", 0.82),
        };
        face.SetResourceReference(Border.BorderBrushProperty, "Line");
        var text = new TextBlock { Text = "Open app", FontSize = 14.5, FontWeight = FontWeights.Bold, VerticalAlignment = VerticalAlignment.Center };
        var open = new Button
        {
            Style = Ui.Res<Style>("PrimaryButton"), Content = text, IsDefault = true, Height = 36, MinWidth = 0,
            Padding = new Thickness(40, 0, 40, 0), VerticalAlignment = VerticalAlignment.Center,
        };
        System.Windows.Automation.AutomationProperties.SetName(open, text.Text);
        open.Click += (_, _) => _done();
        DockPanel.SetDock(open, Dock.Right);
        foot.Children.Add(open);
        if (_firstRun)
        {
            var back = GhostButton("Back");
            back.VerticalAlignment = VerticalAlignment.Center;
            back.Margin = new Thickness(0, 0, 8, 0);
            back.Click += (_, _) => ShowSetupAgain();
            DockPanel.SetDock(back, Dock.Right);
            foot.Children.Add(back);
        }
        return face;
    }

    private List<(WelcomePage Page, string Title)> WelcomePages()
    {
        var known = PageFacts().ToDictionary(p => p.Key);
        return _app.NavPages()
            .Where(n => n.Key != "settings")
            .Select(n => (known.GetValueOrDefault(n.Key) ?? new WelcomePage(n.Key, ""), n.Title))
            .ToList();
    }

    private IEnumerable<WelcomePage> PageFacts()
    {
        bool pawn = _app.Hardware.PawnIoState == Hardware.PawnIoState.Installed;
        return
        [
            new(Plugins.PluginIds.RaceOverlayPage, "32 widgets, also in OBS and VR."),
            new(Plugins.BuiltIn.SessionStatsPlugin.PageKey, "Every session you drive."),
            new(Plugins.PluginIds.SetupsPage, "All your setups, sorted by car."),
            new(Plugins.PluginIds.ControllerPage, "iRacing's settings in plain language."),
            new(Plugins.PluginIds.SimRacingPage, "FOV calculator and companion apps."),
            new(Grr.GrrPlugin.PageKey, "Next race, standings and results."),
            new(Plugins.PluginIds.Displays, "Screens, HDR and audio saved as setups."),
            new(Plugins.PluginIds.WindowProfilesPage, "Any window at an exact size and spot."),
            new(Plugins.PluginIds.OverlayPage, "FPS and temperatures over your game."),
            new("fans", pawn ? "Fan curves, with the BIOS as a safety net." : "Fan curves. Motherboard fans need PawnIO."),
        ];
    }

    private IEnumerable<WelcomeTip> WelcomeTips()
    {
        var tray = _app.Config.Ui.CloseToTray
            ? new WelcomeTip("Close keeps it running", "Quit from the tray icon.")
            : new WelcomeTip("Close quits the app", "Change it in Settings.");
        if (AppIdentity.IsVelocita)
            return
            [
                new("Move widgets in the car", "Drag them while driving."),
                new("Borderless or windowed", "Not exclusive fullscreen."),
                tray,
                new("Nothing goes into the game", "Widgets are separate windows."),
                new("Your stats stay on your PC", "No account, nothing uploaded."),
                new("iRacing files are backed up", "Before anything is changed."),
            ];
        if (AppIdentity.IsGraphica)
            return
            [
                new("Saves as you go", "My designs keeps older copies."),
                new("3D cars download per car", "From Settings or the 3D view."),
                tray,
                new("Find my ID", "Reads your customer ID from iRacing."),
                new("Only your paint files", "Nothing else in iRacing is touched."),
                new("Updates keep your settings", "Only the app itself is replaced."),
            ];
        return
        [
            new("Keybinds work in games", "Each page has its own."),
            new("PawnIO is optional", "For CPU temps and motherboard fans."),
            tray,
            new("Runs as administrator", "Displays and fans need it."),
            new("Fans go back to the BIOS", "Whenever Tecnica quits."),
            new("Updates keep your settings", "Only the app itself is replaced."),
        ];
    }

    private static IEnumerable<WelcomeStep> GraphicaSteps() =>
    [
        new("Pick a car", "New design loads its template."),
        new("Paint in 2D or 3D", "Everything is a layer."),
        new("Set your customer ID", "It names your paint files."),
        new("Save to iRacing", "It reloads right away in a session."),
    ];

    private static Border Card(UIElement child, string background, double vertical = 15)
    {
        var card = new Border { Child = child, Padding = new Thickness(20, vertical, 20, vertical), BorderThickness = new Thickness(Hairline.Width) };
        card.SetResourceReference(Border.BackgroundProperty, background);
        card.SetResourceReference(Border.BorderBrushProperty, "Line");
        card.SetResourceReference(Border.CornerRadiusProperty, "R.Control");
        return card;
    }

    private Border PageCard(WelcomePage page, string title, bool compact = false)
    {
        var arrow = new Icon { Data = Ui.Res<Geometry>("I.ArrowRight"), Width = 18, Height = 18, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0) };
        DockPanel.SetDock(arrow, Dock.Right);
        var name = Label(title, CardTitleSize, "Heading", FontWeights.SemiBold);
        name.TextWrapping = TextWrapping.NoWrap;
        name.TextTrimming = TextTrimming.CharacterEllipsis;
        name.VerticalAlignment = VerticalAlignment.Center;
        TextFit.TipWhenTrimmed(name);
        var text = new StackPanel { Children = { new DockPanel { LastChildFill = true, Children = { arrow, name } } } };
        if (page.Text.Length > 0)
        {
            var line = Label(page.Text, CardTextSize, "TextMuted");
            line.Margin = new Thickness(0, compact ? 6 : 8, 0, 0);
            text.Children.Add(line);
        }
        var tile = Card(text, "SurfaceAlt", compact ? 9 : 15);
        tile.Focusable = true;
        tile.FocusVisualStyle = Ui.Res<Style>("FocusRing");
        tile.Cursor = Cursors.Hand;
        tile.ToolTip = $"Open {title}";
        System.Windows.Automation.AutomationProperties.SetName(tile, $"Open {title}");
        void Hover()
        {
            tile.SetResourceReference(Border.BorderBrushProperty, tile.IsMouseOver ? "LineStrong" : "Line");
            arrow.SetResourceReference(Control.ForegroundProperty, tile.IsMouseOver ? "AccentText" : "TextFaint");
        }
        Hover();
        tile.MouseEnter += (_, _) => Hover();
        tile.MouseLeave += (_, _) => Hover();
        tile.MouseLeftButtonUp += (_, e) =>
        {
            e.Handled = true;
            Open(page.Key);
        };
        tile.KeyDown += (_, e) =>
        {
            if (e.Key is not (Key.Space or Key.Enter)) return;
            e.Handled = true;
            Open(page.Key);
        };
        return tile;
    }

    private void Open(string key)
    {
        if (_open is { } open) open(key);
        else _done();
    }

    private static Border StepCard(int number, WelcomeStep step)
    {
        var digit = new TextBlock
        {
            Text = number.ToString(System.Globalization.CultureInfo.InvariantCulture), FontSize = 21, FontWeight = FontWeights.Bold,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
        };
        digit.SetResourceReference(TextBlock.ForegroundProperty, "AccentText");
        var well = new Border { Width = 48, Height = 48, BorderThickness = new Thickness(Hairline.Width), Child = digit, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 16, 0) };
        well.SetResourceReference(Border.CornerRadiusProperty, "R.Control");
        well.Background = Faded("Bg", 0.25);
        well.BorderBrush = Faded("Accent", 0.35);
        DockPanel.SetDock(well, Dock.Left);
        var text = Label(step.Text, CardTextSize, "TextMuted");
        text.Margin = new Thickness(0, 4, 0, 0);
        var words = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { Label(step.Title, CardTitleSize, "Heading", FontWeights.SemiBold), text } };
        return Card(new DockPanel { LastChildFill = true, Children = { well, words } }, "SurfaceAlt");
    }

    private static Border TipCard(WelcomeTip tip, double vertical)
    {
        var title = Label(tip.Title, TipTitleSize, "Heading", FontWeights.SemiBold);
        title.TextAlignment = TextAlignment.Center;
        var text = Label(tip.Text, TipTextSize, "TextMuted");
        text.TextAlignment = TextAlignment.Center;
        text.Margin = new Thickness(0, 5, 0, 0);
        var stack = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { title, text } };
        return Card(stack, "Panel", vertical);
    }
}
