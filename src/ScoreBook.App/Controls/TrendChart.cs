using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace ScoreBook.App.Controls;

public sealed class ChartPoint
{
    public ChartPoint(string label, double? value) { Label = label; Value = value; }
    public string Label { get; }
    public double? Value { get; }
}

public sealed class ChartSeries
{
    public ChartSeries(string name, Brush brush, IEnumerable<ChartPoint> points)
    {
        Name = name; Brush = brush; Points = points.ToList();
    }

    public string Name { get; }
    public Brush Brush { get; }
    public List<ChartPoint> Points { get; }
}

/// <summary>无第三方依赖的折线图：支持多条序列、虚线网格、空值断点、反向轴。</summary>
public sealed class TrendChart : FrameworkElement
{
    public static readonly DependencyProperty SeriesSourceProperty = DependencyProperty.Register(
        nameof(SeriesSource), typeof(IEnumerable<ChartSeries>), typeof(TrendChart),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty MinValueProperty = DependencyProperty.Register(
        nameof(MinValue), typeof(double), typeof(TrendChart),
        new FrameworkPropertyMetadata(double.NaN, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty MaxValueProperty = DependencyProperty.Register(
        nameof(MaxValue), typeof(double), typeof(TrendChart),
        new FrameworkPropertyMetadata(double.NaN, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty ValueSuffixProperty = DependencyProperty.Register(
        nameof(ValueSuffix), typeof(string), typeof(TrendChart),
        new FrameworkPropertyMetadata("%", FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty ShowAreaProperty = DependencyProperty.Register(
        nameof(ShowArea), typeof(bool), typeof(TrendChart),
        new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.AffectsRender));

    public IEnumerable<ChartSeries>? SeriesSource
    {
        get => (IEnumerable<ChartSeries>?)GetValue(SeriesSourceProperty);
        set => SetValue(SeriesSourceProperty, value);
    }

    public double MinValue { get => (double)GetValue(MinValueProperty); set => SetValue(MinValueProperty, value); }
    public double MaxValue { get => (double)GetValue(MaxValueProperty); set => SetValue(MaxValueProperty, value); }
    public string ValueSuffix { get => (string)GetValue(ValueSuffixProperty); set => SetValue(ValueSuffixProperty, value); }
    public bool ShowArea { get => (bool)GetValue(ShowAreaProperty); set => SetValue(ShowAreaProperty, value); }

    private static SolidColorBrush Res(string key, Color fallback)
        => Application.Current?.TryFindResource(key) as SolidColorBrush ?? new SolidColorBrush(fallback);

    protected override void OnRender(DrawingContext dc)
    {
        var w = ActualWidth;
        var h = ActualHeight;
        if (w < 40 || h < 40) return;

        var textBrush = Res("TextMuted", Color.FromRgb(0x6A, 0x69, 0x61));
        var gridBrush = Res("ChartGrid", Color.FromRgb(0xEA, 0xEA, 0xE5));
        var cardBrush = Res("BgCard", Colors.White);

        var series = SeriesSource?.Where(s => s.Points.Count > 0).ToList() ?? new List<ChartSeries>();
        var left = 44.0;
        var right = 12.0;
        var top = 14.0;
        var bottom = 28.0;
        var plotW = w - left - right;
        var plotH = h - top - bottom;
        if (plotW <= 10 || plotH <= 10) return;

        var values = series.SelectMany(s => s.Points).Select(p => p.Value).Where(v => v.HasValue).Select(v => v!.Value).ToList();

        double min, max;
        if (values.Count == 0) { min = 0; max = 100; }
        else
        {
            min = double.IsNaN(MinValue) ? Math.Max(0, Math.Floor(values.Min() / 10) * 10 - 10) : MinValue;
            max = double.IsNaN(MaxValue) ? Math.Min(100, Math.Ceiling(values.Max() / 10) * 10 + 5) : MaxValue;
            if (max - min < 1) { max = min + 10; }
        }

        // 横向网格 + 纵轴刻度
        const int ticks = 4;
        var axis = new Pen(gridBrush, 1);
        for (var i = 0; i <= ticks; i++)
        {
            var v = min + (max - min) * i / ticks;
            var y = top + plotH - plotH * i / ticks;
            dc.DrawLine(axis, new Point(left, y), new Point(left + plotW, y));

            var ft = Text(v.ToString("0", CultureInfo.InvariantCulture) + ValueSuffix, 10, textBrush);
            dc.DrawText(ft, new Point(left - ft.Width - 8, y - ft.Height / 2));
        }

        if (series.Count == 0) return;
        var maxPoints = series.Max(s => s.Points.Count);
        if (maxPoints == 0) return;

        double X(int i) => maxPoints == 1 ? left + plotW / 2 : left + plotW * i / (maxPoints - 1);
        double Y(double v) => top + plotH - (v - min) / (max - min) * plotH;

        // X 轴标签（最多 6 个，避免拥挤）
        var step = Math.Max(1, (int)Math.Ceiling(maxPoints / 6.0));
        for (var i = 0; i < maxPoints; i += step)
        {
            var label = series[0].Points[i].Label;
            if (string.IsNullOrWhiteSpace(label)) continue;
            var ft = Text(label, 10, textBrush);
            var x = X(i) - ft.Width / 2;
            x = Math.Max(0, Math.Min(w - ft.Width, x));
            dc.DrawText(ft, new Point(x, top + plotH + 8));
        }

        foreach (var s in series)
        {
            var line = new Pen(s.Brush, 2.4) { LineJoin = PenLineJoin.Round, StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };

            var geo = new StreamGeometry();
            using (var g = geo.Open())
            {
                var started = false;
                for (var i = 0; i < s.Points.Count; i++)
                {
                    var v = s.Points[i].Value;
                    if (!v.HasValue) { started = false; continue; }
                    var p = new Point(X(i), Y(v.Value));
                    if (!started) { g.BeginFigure(p, false, false); started = true; }
                    else g.LineTo(p, true, true);
                }
            }
            geo.Freeze();

            if (ShowArea)
            {
                var area = new StreamGeometry();
                using (var g = area.Open())
                {
                    var i0 = s.Points.FindIndex(p => p.Value.HasValue);
                    if (i0 >= 0)
                    {
                        var lastIdx = s.Points.FindLastIndex(p => p.Value.HasValue);
                        g.BeginFigure(new Point(X(i0), top + plotH), true, true);
                        for (var i = i0; i <= lastIdx; i++)
                        {
                            if (!s.Points[i].Value.HasValue) continue;
                            g.LineTo(new Point(X(i), Y(s.Points[i].Value!.Value)), true, true);
                        }
                        g.LineTo(new Point(X(lastIdx), top + plotH), true, true);
                    }
                }
                area.Freeze();
                var areaBrush = new SolidColorBrush(((SolidColorBrush)s.Brush).Color) { Opacity = 0.12 };
                areaBrush.Freeze();
                dc.DrawGeometry(areaBrush, null, area);
            }

            dc.DrawGeometry(null, line, geo);

            for (var i = 0; i < s.Points.Count; i++)
            {
                if (!s.Points[i].Value.HasValue) continue;
                var p = new Point(X(i), Y(s.Points[i].Value!.Value));
                dc.DrawEllipse(cardBrush, new Pen(s.Brush, 2.2), p, 3.6, 3.6);
            }
        }
    }

    private static FormattedText Text(string text, double size, Brush brush)
    {
        return new FormattedText(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
            new Typeface("Microsoft YaHei UI"), size, brush, VisualTreeHelper.GetDpi(new DrawingVisual()).PixelsPerDip);
    }
}
