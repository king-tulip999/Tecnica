using System.Windows;
using System.Windows.Controls;
using Core.Services;
using Core.SimRacing.IracingFiles;
using Core.Theme;

namespace Core.Views;

internal sealed class IracingSetupList : StackPanel
{
    private readonly AppServices _app;
    private readonly bool _big;
    private readonly HashSet<string> _open = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _errors = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, IReadOnlyList<SetupValue>> _undo = new(StringComparer.OrdinalIgnoreCase);
    private SettingsSession? _demo;

    public IracingSetupList(AppServices app, bool big)
    {
        _app = app;
        _big = big;
        Fill();
    }

    public event Action? Changed;

    public string Summary { get; private set; } = "";

    public static List<SetupCheck> Checks(AppServices app, SettingsSession? demo = null)
    {
        SettingsSession? session = demo;
        if (session is null && !app.Demo)
        {
            try { session = SetupChecks.Read(); }
            catch (Exception ex) when (ex is System.IO.IOException or UnauthorizedAccessException) { session = null; }
        }
        return SetupChecks.Run(session, app.Config.SimRacing.IracingController.SetupTicked);
    }

    private SettingsSession? DemoSession()
    {
        if (!_app.Demo) return null;
        if (_demo is null)
        {
            var ws = new Workspace(_app.Config.SimRacing.IracingController, demo: true);
            ws.Load();
            _demo = ws.Session;
        }
        return _demo;
    }

    private double TitleSize => _big ? 17 : 13.5;
    private double TextSize => _big ? 15 : 12.5;

    private void Fill()
    {
        Children.Clear();
        var checks = Checks(_app, DemoSession());
        int done = checks.Count(c => c.Done);
        Summary = $"{done} of {checks.Count} done";
        if (_big)
        {
            for (int i = 0; i < checks.Count; i++) Children.Add(Row(checks[i], i > 0));
            return;
        }
        var count = new TextBlock { Text = Summary, FontSize = TextSize, VerticalAlignment = VerticalAlignment.Center };
        count.SetResourceReference(TextBlock.ForegroundProperty, "TextMuted");
        var track = new Border { Height = 4, Margin = new Thickness(0, 8, 0, 4) };
        track.SetResourceReference(Border.BackgroundProperty, "Line");
        track.SetResourceReference(Border.CornerRadiusProperty, "R.Control");
        var bar = new Border { HorizontalAlignment = HorizontalAlignment.Left };
        bar.SetResourceReference(Border.BackgroundProperty, "Accent");
        bar.SetResourceReference(Border.CornerRadiusProperty, "R.Control");
        track.Child = bar;
        double share = checks.Count == 0 ? 0 : (double)done / checks.Count;
        track.SizeChanged += (_, e) => bar.Width = Math.Max(0, e.NewSize.Width * share);
        Children.Add(new DockPanel { LastChildFill = false, Children = { count } });
        Children.Add(track);
        for (int i = 0; i < checks.Count; i++) Children.Add(Row(checks[i], i > 0));
    }

    private FrameworkElement Row(SetupCheck check, bool line)
    {
        var title = new TextBlock
        {
            Text = check.Title, FontSize = TitleSize, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center,
            TextWrapping = _big ? TextWrapping.NoWrap : TextWrapping.Wrap, TextTrimming = _big ? TextTrimming.CharacterEllipsis : TextTrimming.None,
        };
        if (_big) TextFit.TipWhenTrimmed(title);
        title.SetResourceReference(TextBlock.ForegroundProperty, check.Done && !check.ByHand ? "TextMuted" : "Heading");
        var tick = new CheckBox
        {
            Style = Ui.Res<Style>("Switch"), IsChecked = check.Done, Content = title, VerticalAlignment = VerticalAlignment.Center,
            IsHitTestVisible = check.ByHand, IsTabStop = check.ByHand,
        };
        System.Windows.Automation.AutomationProperties.SetName(tick, check.Title);
        tick.Click += (_, _) => Ticked(check, tick.IsChecked == true);

        bool open = _open.Contains(check.Id);
        var chevron = Ui.FoldChevron(open);
        chevron.Margin = new Thickness(6, 0, 0, 0);
        var howText = new TextBlock { Text = "How?", FontSize = TextSize, VerticalAlignment = VerticalAlignment.Center };
        howText.SetResourceReference(TextBlock.ForegroundProperty, "TextMuted");
        var how = new Button
        {
            Style = Ui.Res<Style>("QuietButton"), VerticalAlignment = VerticalAlignment.Center, Padding = new Thickness(8, 4, 8, 4),
            Content = new StackPanel { Orientation = Orientation.Horizontal, Children = { howText, chevron } },
        };
        System.Windows.Automation.AutomationProperties.SetName(how, "How: " + check.Title);
        DockPanel.SetDock(how, Dock.Right);
        var head = new DockPanel { LastChildFill = true };
        if (!_big) head.Children.Add(how);
        if (!check.ByHand && (!check.Done || _undo.ContainsKey(check.Id)))
        {
            bool undo = check.Done;
            var act = new Button
            {
                Content = undo ? "Undo" : "Fix for me", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 2, 0),
                ToolTip = undo ? "Puts iRacing's setting back as it was" : "Changes it in iRacing's settings and keeps a backup",
            };
            System.Windows.Automation.AutomationProperties.SetName(act, (undo ? "Undo: " : "Fix for me: ") + check.Title);
            act.Click += (_, _) => { if (undo) Undo(check); else Fix(check); };
            DockPanel.SetDock(act, Dock.Right);
            head.Children.Add(act);
        }
        if (check.Now is { } now)
        {
            var state = new TextBlock { Text = now, FontSize = TextSize, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 4, 0) };
            state.SetResourceReference(TextBlock.ForegroundProperty, "WarnDeep");
            DockPanel.SetDock(state, Dock.Right);
            head.Children.Add(state);
        }
        head.Children.Add(tick);

        var body = new StackPanel { Margin = new Thickness(0, _big ? 5 : 7, 0, _big ? 5 : 7) };
        body.Children.Add(head);
        _errors.TryGetValue(check.Id, out var error);
        var row = new Border { Child = body };
        if (line)
        {
            row.BorderThickness = new Thickness(0, Hairline.Width, 0, 0);
            row.SetResourceReference(Border.BorderBrushProperty, "Line");
        }
        if (_big)
        {
            var under = new TextBlock
            {
                Text = error ?? check.Short, FontSize = TextSize, TextWrapping = TextWrapping.NoWrap, Margin = new Thickness(28, 2, 0, 0),
            };
            under.TextTrimming = TextTrimming.CharacterEllipsis;
            under.SetResourceReference(TextBlock.ForegroundProperty, error is null ? "TextMuted" : "WarnDeep");
            TextFit.TipWhenTrimmed(under);
            body.Children.Add(under);
            return row;
        }
        var detail = new TextBlock { Text = check.How, FontSize = TextSize, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(28, 6, 12, 0), Visibility = open ? Visibility.Visible : Visibility.Collapsed };
        detail.SetResourceReference(TextBlock.ForegroundProperty, "TextMuted");
        body.Children.Add(detail);
        how.Click += (_, _) =>
        {
            bool show = detail.Visibility != Visibility.Visible;
            detail.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
            Ui.SetFold(chevron, show);
            if (show) _open.Add(check.Id); else _open.Remove(check.Id);
        };
        if (error is not null)
        {
            var note = new TextBlock { Text = error, FontSize = TextSize, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(28, 6, 12, 0) };
            note.SetResourceReference(TextBlock.ForegroundProperty, "WarnDeep");
            body.Children.Add(note);
        }
        return row;
    }

    private void Ticked(SetupCheck check, bool on)
    {
        _errors.Remove(check.Id);
        if (check.ByHand)
        {
            var ticked = _app.Config.SimRacing.IracingController.SetupTicked;
            if (on) ticked.Add(check.Id); else ticked.Remove(check.Id);
            _app.Save();
        }
        Fill();
        Changed?.Invoke();
    }

    private void Fix(SetupCheck check)
    {
        _errors.Remove(check.Id);
        IReadOnlyList<SetupValue> before = Array.Empty<SetupValue>();
        string? error = _app.Demo ? "Not in demo mode." : SetupChecks.Fix(check.Id, out before);
        if (error is not null) _errors[check.Id] = error;
        else if (before.Count > 0) _undo[check.Id] = before;
        Fill();
        Changed?.Invoke();
    }

    private void Undo(SetupCheck check)
    {
        _errors.Remove(check.Id);
        if (!_undo.TryGetValue(check.Id, out var before)) return;
        string? error = _app.Demo ? "Not in demo mode." : SetupChecks.Restore(before);
        if (error is not null) _errors[check.Id] = error;
        else _undo.Remove(check.Id);
        Fill();
        Changed?.Invoke();
    }
}
