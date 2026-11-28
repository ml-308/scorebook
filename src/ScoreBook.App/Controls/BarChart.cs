using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace ScoreBook.App.Controls;

public sealed class BarItem
{
    public BarItem(string label, double? value) { Label = label; Value = value; }
    public string Label { get; }
    public double? Value { get; }
}

/// <summary>无第三方依赖的柱状图：按 0–100 比例绘制，空值不画柱。</summary>
public sealed class BarChart : FrameworkElement
{
    public static readonly DependencyProperty ItemsSourceProperty = DependencyProperty.Register(
        nameof(ItemsSource), typeof(IEnumerable<BarItem>), typeof(BarChart),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public IEnumerable<BarItem>? ItemsSource
    {
        get => (IEnumerable<BarItem>?)GetValue(ItemsSourceProperty);
        set => SetValue(ItemsSourceProperty, value);
    }

    private static SolidColorBrush Res(string key, Color fallback)
        => Application.Current?.TryFindResource(key) as SolidColorBrush ?? new SolidColorBrush(fallback);

    protected override void OnRender(DrawingContext dc)
    {
        var w = ActualWidth;
        var h = ActualHeight;
        if (w < 40 || h < 40) return;

        var items = ItemsSource?.ToList() ?? new List<BarItem>();
        if (items.Count == 0) return;

        var textBrush = Res("TextMuted", Color.FromRgb(0x6A, 0x69, 0x61));
        var gridBrush = Res("ChartGrid", Color.FromRgb(0xEA, 0xEA, 0xE5));
        var barBrush = Res("Primary", Color.FromRgb(0x1D, 0xB9, 0x54));
        var inkBrush = Res("PrimaryInk", Color.FromRgb(0x0F, 0x7A, 0x36));

        var left = 44.0;
        var top = 12.0;
        var bottom = 28.0;
        var plotW = w - left - 8;
        var plotH = h - top - bottom;
        if (plotW <= 10 || plotH <= 10) return;

        var pen = new Pen(gridBrush, 1);
        for (var i = 0; i <= 4; i++)
        {
            var y = top + plotH - plotH * i / 4;
            dc.DrawLine(pen, new Point(left, y), new Point(left + plotW, y));
            var ft = Text((i * 25) + "%", 10, textBrush);
            dc.DrawText(ft, new Point(left - ft.Width - 8, y - ft.Height / 2));
        }

        var slot = plotW / items.Count;
        var barW = Math.Min(34, slot * 0.54);

        for (var i = 0; i < items.Count; i++)
        {
            var cx = left + slot * i + slot / 2;
            var label = Text(items[i].Label, 10, textBrush);
            var labelX = Math.Max(0, Math.Min(w - label.Width, cx - label.Width / 2));
            dc.DrawText(label, new Point(labelX, top + plotH + 8));

            if (!items[i].Value.HasValue) continue;
            var v = Math.Max(0, Math.Min(100, items[i].Value!.Value));
            var barH = plotH * v / 100.0;
            var rect = new Rect(cx - barW / 2, top + plotH - barH, barW, barH);
            var r = new RectangleGeometry(rect, 4, 4);
            r.Freeze();
            dc.DrawGeometry(barBrush, null, r);

            var vt = Text(v.ToString("0.0", CultureInfo.InvariantCulture) + "%", 10, inkBrush);
            dc.DrawText(vt, new Point(cx - vt.Width / 2, top + plotH - barH - vt.Height - 3));
        }
    }

    private static FormattedText Text(string text, double size, Brush brush)
        => new(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
            new Typeface("Microsoft YaHei UI"), size, brush, VisualTreeHelper.GetDpi(new DrawingVisual()).PixelsPerDip);
}
