using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Core.Views.Pages;

internal static class CarPickItems
{
    public const double CarWidth = 262, ClassWidth = 188;

    public static CheckBox Item(string name, double width, string colour, bool dot, bool isChecked, FrameworkElement? side = null)
    {
        var text = TextFit.TipWhenTrimmed(new TextBlock { Text = name, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center });
        var content = new DockPanel();
        if (side is not null)
        {
            DockPanel.SetDock(side, Dock.Right);
            content.Children.Add(side);
        }
        if (dot)
        {
            var mark = new Border { Width = 8, Height = 8, Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center };
            mark.SetResourceReference(Border.BackgroundProperty, colour);
            mark.SetResourceReference(Border.CornerRadiusProperty, "R.Tiny");
            DockPanel.SetDock(mark, Dock.Left);
            content.Children.Add(mark);
        }
        content.Children.Add(text);
        var box = new CheckBox
        {
            Content = content, IsChecked = isChecked, Width = width - 8, Margin = new Thickness(4, 2, 4, 2),
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
        };
        var wash = new Border { Child = box, Margin = new Thickness(0, 0, 6, 3) };
        wash.SetResourceReference(Border.CornerRadiusProperty, "R.Small");
        void Paint()
        {
            if (box.IsChecked == true) wash.SetResourceReference(Border.BackgroundProperty, colour + "Soft");
            else wash.Background = Brushes.Transparent;
        }
        Paint();
        box.Checked += (_, _) => Paint();
        box.Unchecked += (_, _) => Paint();
        box.Tag = wash;
        return box;
    }

    public static StackPanel GroupHead(string name, string colour, TextBlock count)
    {
        var title = new TextBlock { Text = name, FontWeight = FontWeights.Bold, VerticalAlignment = VerticalAlignment.Center };
        title.SetResourceReference(TextBlock.ForegroundProperty, colour);
        count.Style = Ui.Res<Style>("Caption");
        count.VerticalAlignment = VerticalAlignment.Center;
        count.Margin = new Thickness(8, 0, 0, 0);
        var line = new Border { Height = 2, Opacity = 0.5, Margin = new Thickness(0, 4, 6, 6) };
        line.SetResourceReference(Border.BackgroundProperty, colour);
        line.SetResourceReference(Border.CornerRadiusProperty, "R.Tiny");
        return new StackPanel { Margin = new Thickness(0, 8, 0, 0), Children = { new TrimRow { Children = { title, count } }, line } };
    }
}
