using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Core.Theme;

namespace Core.Controls;

public class BrandMark : FrameworkElement
{
    public static readonly DependencyProperty ForegroundProperty = DependencyProperty.Register(
        nameof(Foreground), typeof(Brush), typeof(BrandMark), new FrameworkPropertyMetadata(Brushes.White, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty AccentProperty = DependencyProperty.Register(
        nameof(Accent), typeof(Brush), typeof(BrandMark), new FrameworkPropertyMetadata(Brushes.White, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty TrimmedProperty = DependencyProperty.Register(
        nameof(Trimmed), typeof(bool), typeof(BrandMark), new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

    public bool Trimmed
    {
        get => (bool)GetValue(TrimmedProperty);
        set => SetValue(TrimmedProperty, value);
    }

    public Brush Foreground
    {
        get => (Brush)GetValue(ForegroundProperty);
        set => SetValue(ForegroundProperty, value);
    }

    public Brush Accent
    {
        get => (Brush)GetValue(AccentProperty);
        set => SetValue(AccentProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        if (!Trimmed) return base.MeasureOverride(availableSize);
        var ink = Brand.InkBounds;
        double height = double.IsNaN(Height) ? 0 : Height;
        return new Size(height * ink.Width / ink.Height, height);
    }

    protected override void OnRender(DrawingContext dc)
    {
        if (Foreground is not SolidColorBrush ink || Accent is not SolidColorBrush accent || ActualWidth <= 0) return;
        double pixelsPerDip = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        if (Trimmed)
        {
            var bounds = Brand.InkBounds;
            double side = ActualHeight / bounds.Height;
            Brand.Draw(dc, new Rect(-bounds.X * side, -bounds.Y * side, side, side), ink.Color, accent.Color, pixelsPerDip);
            return;
        }
        var edge = VisualTreeHelper.GetParent(this) is Border host ? host.BorderThickness : new Thickness(0);
        var tile = new Rect(-edge.Left, -edge.Top, ActualWidth + edge.Left + edge.Right, ActualHeight + edge.Top + edge.Bottom);
        Brand.Draw(dc, tile, ink.Color, accent.Color, pixelsPerDip);
    }
}
