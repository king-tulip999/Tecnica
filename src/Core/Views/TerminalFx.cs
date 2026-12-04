using System.Globalization;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Core.Views;

internal static partial class TerminalFx
{
    public static readonly DependencyProperty TypesProperty =
        DependencyProperty.RegisterAttached("Types", typeof(bool), typeof(TerminalFx), new PropertyMetadata(false));

    private const double TypeCharsPerMs = 0.09, CountMs = 520, FlashMs = 160, DialogMs = 210;
    private static readonly List<Func<double, bool>> Jobs = new();
    private static bool _hooked;

    public static void SetTypes(DependencyObject d, bool on) => d.SetValue(TypesProperty, on);

    public static void Install()
    {
        EventManager.RegisterClassHandler(typeof(TextBlock), FrameworkElement.LoadedEvent, new RoutedEventHandler(OnTextLoaded));
        EventManager.RegisterClassHandler(typeof(ButtonBase), ButtonBase.ClickEvent, new RoutedEventHandler(OnClick));
        EventManager.RegisterClassHandler(typeof(TextBox), UIElement.GotKeyboardFocusEvent, new KeyboardFocusChangedEventHandler(OnFocus));
        EventManager.RegisterClassHandler(typeof(TextBox), UIElement.LostKeyboardFocusEvent, new KeyboardFocusChangedEventHandler(OnBlur));
    }

    private static void Run(Func<double, bool> step)
    {
        long start = Environment.TickCount64;
        Jobs.Add(ms => step(ms - start));
        if (_hooked) return;
        _hooked = true;
        CompositionTarget.Rendering += Frame;
    }

    private static void Frame(object? sender, EventArgs e)
    {
        long now = Environment.TickCount64;
        for (int i = Jobs.Count - 1; i >= 0; i--)
            if (!Jobs[i](now)) Jobs.RemoveAt(i);
        if (Jobs.Count > 0) return;
        CompositionTarget.Rendering -= Frame;
        _hooked = false;
    }

    private static void OnTextLoaded(object sender, RoutedEventArgs e)
    {
        if (sender is not TextBlock tb) return;
        if (!(bool)tb.GetValue(TypesProperty) && IsHeading(tb)) Prompt(tb);
        if ((bool)tb.GetValue(TypesProperty)) Type(tb);
        else if (tb is FigureText || ReferenceEquals(tb.Style, Ui.Res<Style>("BigValue"))) CountUp(tb);
    }

    private static bool IsHeading(TextBlock tb) =>
        (Same(tb.Style, "Eyebrow") || Same(tb.Style, "H2"))
        && tb.Text.Length is > 1 and < 40 && tb.TemplatedParent is null && !InButton(tb);

    private static bool Same(Style? style, string key)
    {
        if (style is null || Application.Current.TryFindResource(key) is not Style app) return false;
        if (ReferenceEquals(style, app)) return true;
        if (style.Setters.Count != app.Setters.Count) return false;
        for (int i = 0; i < app.Setters.Count; i++)
            if (style.Setters[i] is not Setter a || app.Setters[i] is not Setter b || a.Property != b.Property || !Equals(a.Value?.ToString(), b.Value?.ToString())) return false;
        return true;
    }

    private static bool InButton(DependencyObject at)
    {
        for (var p = VisualTreeHelper.GetParent(at); p is not null; p = VisualTreeHelper.GetParent(p))
            if (p is ButtonBase or Window) return p is ButtonBase;
        return false;
    }

    public static T Prompted<T>(T tb) where T : TextBlock { Prompt(tb); return tb; }

    private static void Prompt(TextBlock tb)
    {
        tb.SetValue(TypesProperty, true);
        if (tb.Inlines.FirstInline is System.Windows.Documents.Run { Text: "// " }) return;
        string text = tb.Text;
        tb.Inlines.Clear();
        var slash = new System.Windows.Documents.Run("// ");
        slash.SetResourceReference(TextElement.ForegroundProperty, "TextFaint");
        tb.Inlines.Add(slash);
        tb.Inlines.Add(new System.Windows.Documents.Run(text));
    }

    public static void Type(TextBlock tb)
    {
        if (tb.Inlines.LastInline is not System.Windows.Documents.Run run || run.Text.Length < 2) return;
        string full = run.Text, shown = "";
        run.Text = shown;
        Run(ms =>
        {
            if (run.Text != shown) return false;
            int n = Math.Min(full.Length, (int)(ms * TypeCharsPerMs) + 1);
            shown = full[..n];
            run.Text = shown;
            return n < full.Length;
        });
    }

    [GeneratedRegex(@"^(\D*?)(-?\d[\d,]*(?:\.\d+)?)(\D*)$", RegexOptions.CultureInvariant)]
    private static partial Regex Number();

    private static void CountUp(TextBlock tb)
    {
        string full = tb.Text;
        if (full.Contains(':')) return;
        var m = Number().Match(full);
        if (!m.Success || !double.TryParse(m.Groups[2].Value.Replace(",", ""), NumberStyles.Float, CultureInfo.InvariantCulture, out double target) || target == 0) return;
        int dot = m.Groups[2].Value.IndexOf('.');
        int places = dot < 0 ? 0 : m.Groups[2].Value.Length - dot - 1;
        string head = m.Groups[1].Value, tail = m.Groups[3].Value, shown = full;
        Run(ms =>
        {
            if (tb.Text != shown) return false;
            double t = Math.Min(1, ms / CountMs), eased = 1 - Math.Pow(1 - t, 3);
            shown = t >= 1 ? full : head + (target * eased).ToString("N" + places, CultureInfo.InvariantCulture) + tail;
            tb.Text = shown;
            return t < 1;
        });
    }

    private static void OnClick(object sender, RoutedEventArgs e)
    {
        if (sender is not ButtonBase b) return;
        b.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0.45, b.Opacity, TimeSpan.FromMilliseconds(FlashMs)) { FillBehavior = FillBehavior.Stop });
    }

    public static void OpenDialog(FrameworkElement dialog)
    {
        var scale = new ScaleTransform(1, 1);
        dialog.RenderTransformOrigin = new Point(0.5, 0.5);
        dialog.RenderTransform = scale;
        var grow = new DoubleAnimationUsingKeyFrames { Duration = TimeSpan.FromMilliseconds(DialogMs), FillBehavior = FillBehavior.Stop };
        grow.KeyFrames.Add(new DiscreteDoubleKeyFrame(0.02, KeyTime.FromPercent(0)));
        grow.KeyFrames.Add(new DiscreteDoubleKeyFrame(0.25, KeyTime.FromPercent(0.2)));
        grow.KeyFrames.Add(new DiscreteDoubleKeyFrame(0.5, KeyTime.FromPercent(0.4)));
        grow.KeyFrames.Add(new DiscreteDoubleKeyFrame(0.75, KeyTime.FromPercent(0.6)));
        grow.KeyFrames.Add(new DiscreteDoubleKeyFrame(1, KeyTime.FromPercent(0.8)));
        scale.BeginAnimation(ScaleTransform.ScaleYProperty, grow);
    }

    public static void HoverMark(FrameworkElement row)
    {
        System.Windows.Documents.Run? mark = null;
        row.MouseEnter += (_, _) =>
        {
            if (mark is not null || FirstText(row) is not { } tb || tb.Inlines.FirstInline is null) return;
            mark = new System.Windows.Documents.Run("> ") { FontWeight = FontWeights.Bold };
            mark.SetResourceReference(TextElement.ForegroundProperty, "AccentText");
            tb.Inlines.InsertBefore(tb.Inlines.FirstInline, mark);
        };
        row.MouseLeave += (_, _) =>
        {
            if (mark?.Parent is TextBlock tb) tb.Inlines.Remove(mark);
            mark = null;
        };
    }

    private static TextBlock? FirstText(DependencyObject at)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(at); i++)
        {
            var child = VisualTreeHelper.GetChild(at, i);
            if (child is TextBlock { Text.Length: > 0, Visibility: Visibility.Visible } tb) return tb;
            if (FirstText(child) is { } found) return found;
        }
        return null;
    }

    public static TextBlock AsciiBox(string title)
    {
        var tb = new TextBlock { FontFamily = new FontFamily("Cascadia Mono, Consolas"), FontSize = 14, HorizontalAlignment = HorizontalAlignment.Center, LineHeight = 17, LineStackingStrategy = LineStackingStrategy.BlockLineHeight };
        string rule = new('─', title.Length + 2);
        void Edge(string text)
        {
            var run = new System.Windows.Documents.Run(text);
            run.SetResourceReference(TextElement.ForegroundProperty, "Accent");
            tb.Inlines.Add(run);
        }
        Edge("┌" + rule + "┐");
        tb.Inlines.Add(new LineBreak());
        Edge("│ ");
        var name = new System.Windows.Documents.Run(title) { FontWeight = FontWeights.SemiBold };
        name.SetResourceReference(TextElement.ForegroundProperty, "Heading");
        tb.Inlines.Add(name);
        Edge(" │");
        tb.Inlines.Add(new LineBreak());
        Edge("└" + rule + "┘");
        return tb;
    }

    private static readonly Dictionary<TextBox, BlockCaret> Carets = new();

    private static void OnFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (sender is not TextBox box || Carets.ContainsKey(box) || AdornerLayer.GetAdornerLayer(box) is not { } layer) return;
        var caret = new BlockCaret(box);
        layer.Add(caret);
        Carets[box] = caret;
        box.CaretBrush = Brushes.Transparent;
    }

    private static void OnBlur(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (sender is not TextBox box || !Carets.Remove(box, out var caret)) return;
        AdornerLayer.GetAdornerLayer(box)?.Remove(caret);
        box.ClearValue(TextBoxBase.CaretBrushProperty);
    }

    private sealed class BlockCaret : Adorner
    {
        private readonly TextBox _box;

        public BlockCaret(TextBox box) : base(box)
        {
            _box = box;
            IsHitTestVisible = false;
            box.SelectionChanged += Redraw;
            box.TextChanged += Redraw;
            box.LayoutUpdated += Redraw;
            var blink = new DoubleAnimationUsingKeyFrames { Duration = TimeSpan.FromMilliseconds(1000), RepeatBehavior = RepeatBehavior.Forever };
            blink.KeyFrames.Add(new DiscreteDoubleKeyFrame(1, KeyTime.FromPercent(0)));
            blink.KeyFrames.Add(new DiscreteDoubleKeyFrame(0, KeyTime.FromPercent(0.55)));
            BeginAnimation(OpacityProperty, blink);
        }

        private Rect _last;

        private void Redraw(object? sender, EventArgs e)
        {
            if (!_box.IsKeyboardFocused) { Detach(); return; }
            var at = Spot();
            if (at == _last) return;
            _last = at;
            InvalidateVisual();
        }

        private void Detach()
        {
            _box.SelectionChanged -= Redraw;
            _box.TextChanged -= Redraw;
            _box.LayoutUpdated -= Redraw;
            BeginAnimation(OpacityProperty, null);
        }

        private Rect Spot()
        {
            if (_box.SelectionLength > 0) return Rect.Empty;
            var r = _box.GetRectFromCharacterIndex(_box.CaretIndex);
            if (r.IsEmpty || double.IsInfinity(r.X)) return Rect.Empty;
            return new Rect(r.X, r.Y + 1, Math.Max(6, r.Height * 0.52), Math.Max(0, r.Height - 2));
        }

        protected override void OnRender(DrawingContext dc)
        {
            if (Spot() is { IsEmpty: false } r)
                dc.DrawRectangle(Ui.Res<Brush>("AccentText"), null, r);
        }
    }
}
