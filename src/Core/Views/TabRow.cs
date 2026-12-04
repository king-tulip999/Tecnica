using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace Core.Views;

internal sealed class TabRow : Panel, IFrameStep
{
    private const double TightestPad = 6, GlideMs = 300, BarHeight = 2;
    private double _widestPad = -1;

    internal static bool Glide { get; set; }

    private Rect? _shown, _from, _to;
    private double _start;
    private UIElement? _picked;

    public TabRow()
    {
        AddHandler(ToggleButton.CheckedEvent, new RoutedEventHandler((_, _) => PlaceBar(true)));
    }

    private void PlaceBar(bool animate)
    {
        if (!Glide) return;
        var tab = InternalChildren.OfType<ToggleButton>().FirstOrDefault(t => t.IsChecked == true);
        Rect? to = tab is null || tab.RenderSize.Width <= 0 ? null : new Rect(tab.TranslatePoint(new Point(0, 0), this), tab.RenderSize);
        bool moved = !ReferenceEquals(tab, _picked);
        _picked = tab;
        if (to == _to) return;
        _to = to;
        if (animate && moved && Motion.Flourish && _shown is not null && to is not null)
        {
            _from = _shown;
            _start = FrameDriver.Now;
            FrameDriver.Run(this);
            return;
        }
        if (_from is not null) return;
        _shown = to;
        InvalidateVisual();
    }

    public bool Step(double now)
    {
        double t = Math.Clamp((now - _start) / GlideMs, 0, 1);
        if (_from is not { } a || _to is not { } b || t >= 1)
        {
            _from = null;
            _shown = _to;
            InvalidateVisual();
            return false;
        }
        double lead = FrameDriver.EaseOut(Math.Clamp(t * 1.35, 0, 1)), trail = FrameDriver.Spring(t);
        bool right = b.X >= a.X;
        double left = a.X + (b.X - a.X) * (right ? trail : lead);
        double end = a.Right + (b.Right - a.Right) * (right ? lead : trail);
        _shown = new Rect(Math.Min(left, end), b.Y, Math.Abs(end - left), b.Height);
        InvalidateVisual();
        return true;
    }

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        if (!Glide || _shown is not { Width: > 0 } box || (TryFindResource("NavAccent") ?? TryFindResource("Accent")) is not Brush ink) return;
        dc.DrawRectangle(ink, null, new Rect(box.X, box.Bottom - BarHeight, box.Width, BarHeight));
    }

    internal double TightestWidth { get; private set; }

    protected override Size MeasureOverride(Size available)
    {
        var tabs = InternalChildren.OfType<Control>().ToList();
        if (tabs.Count == 0) return new Size(0, 0);
        if (_widestPad < 0) _widestPad = tabs[0].Padding.Left;
        var free = new Size(double.PositiveInfinity, available.Height);
        foreach (var tab in tabs) tab.Measure(free);
        double fixedWidth = tabs.Sum(t => t.DesiredSize.Width - t.Padding.Left - t.Padding.Right);
        TightestWidth = fixedWidth + 2 * TightestPad * tabs.Count;
        if (!double.IsInfinity(available.Width))
        {
            double pad = Math.Floor(Math.Clamp((available.Width - fixedWidth) / (2 * tabs.Count), TightestPad, Math.Max(TightestPad, _widestPad)));
            foreach (var tab in tabs)
            {
                if (tab.Padding.Left == pad) continue;
                tab.Padding = new Thickness(pad, tab.Padding.Top, pad, tab.Padding.Bottom);
                tab.Measure(free);
            }
        }
        double width = tabs.Sum(t => t.DesiredSize.Width), height = tabs.Max(t => t.DesiredSize.Height);
        if (double.IsInfinity(available.Width)) return new Size(width, height);
        var rows = Rows(available.Width);
        return new Size(Math.Min(width, available.Width), height * rows.Count);
    }

    private List<List<UIElement>> Rows(double limit)
    {
        var rows = new List<List<UIElement>> { new() };
        double x = 0;
        foreach (UIElement child in InternalChildren)
        {
            double w = child.DesiredSize.Width;
            if (rows[^1].Count > 0 && x + w > limit + 0.5)
            {
                rows.Add(new());
                x = 0;
            }
            rows[^1].Add(child);
            x += w;
        }
        return rows;
    }

    protected override Size ArrangeOverride(Size final)
    {
        var rows = Rows(final.Width);
        double rowHeight = rows.Count == 0 ? 0 : final.Height / rows.Count;
        for (int r = 0; r < rows.Count; r++)
        {
            double used = rows[r].Sum(c => c.DesiredSize.Width);
            double x = HorizontalAlignment == HorizontalAlignment.Stretch ? Math.Max(0, Math.Floor((final.Width - used) / 2)) : 0;
            foreach (var child in rows[r])
            {
                child.Arrange(new Rect(x, r * rowHeight, child.DesiredSize.Width, rowHeight));
                x += child.DesiredSize.Width;
            }
        }
        Dispatcher.BeginInvoke(() => PlaceBar(false), System.Windows.Threading.DispatcherPriority.Render);
        return final;
    }
}
