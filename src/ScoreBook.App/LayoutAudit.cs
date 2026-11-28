using System.Globalization;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace ScoreBook.App;

/// <summary>布局体检：可见文字是否被裁切、是否横向溢出窗口、关键控件是否真的渲染出了内容。</summary>
public static class LayoutAudit
{
    public static string Write(Visual root, string outputDir, string page, StringBuilder log)
    {
        var clipped = new List<string>();
        var overflow = new List<string>();
        var visibleText = 0;
        var bounds = new Rect(0, 0, 1320, 820);

        Walk(root, fe =>
        {
            if (!EffectivelyVisible(fe)) return;

            if (fe is TextBlock tb && !string.IsNullOrWhiteSpace(tb.Text) && tb.ActualWidth > 0)
            {
                visibleText++;
                var ft = new FormattedText(tb.Text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
                    new Typeface(tb.FontFamily, tb.FontStyle, tb.FontWeight, tb.FontStretch),
                    tb.FontSize, Brushes.Black, 1.0);

                if (tb.TextWrapping == TextWrapping.NoWrap && tb.TextTrimming == TextTrimming.None
                    && ft.Width > tb.ActualWidth + 2)
                    clipped.Add($"{Trim(tb.Text)} 需要{ft.Width:0}px/可用{tb.ActualWidth:0}px");
            }

            if (fe.ActualWidth > 1 && fe.ActualHeight > 1)
            {
                try
                {
                    var tl = fe.TransformToAncestor((Visual)root).Transform(new Point(0, 0));
                    var rect = new Rect(tl, new Size(fe.ActualWidth, fe.ActualHeight));
                    if (rect.Right > bounds.Right + 1 || rect.Left < -1 || rect.Top < -1)
                        overflow.Add($"{fe.GetType().Name} L{rect.Left:0} T{rect.Top:0} R{rect.Right:0}");
                }
                catch { }
            }
        });

        log.AppendLine($"--- {page} ---");
        log.AppendLine($"  可见文本 {visibleText} · 裁切 {clipped.Count} · 横向溢出 {overflow.Count}");
        foreach (var c in clipped.Take(10)) log.AppendLine("   裁切: " + c);
        foreach (var o in overflow.Take(10)) log.AppendLine("   溢出: " + o);

        var colors = SampleColors(root);
        log.AppendLine("  用色: " + colors);
        log.AppendLine();
        return colors;
    }

    /// <summary>祖先全部可见才算真的看得见（Collapsed 的父级不会让子元素 IsVisible 变 false 于离屏布局）。</summary>
    private static bool EffectivelyVisible(DependencyObject node)
    {
        var current = node;
        while (current is not null)
        {
            if (current is UIElement ui && ui.Visibility != Visibility.Visible) return false;
            current = VisualTreeHelper.GetParent(current);
        }
        return true;
    }

    /// <summary>统计控件区域内“非背景”的像素比例，用来确认图表真的画出了东西。</summary>
    public static double InkRatio(FrameworkElement element)
    {
        try
        {
            var w = (int)element.ActualWidth;
            var h = (int)element.ActualHeight;
            if (w < 2 || h < 2) return 0;

            var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(element);
            var buffer = new byte[w * h * 4];
            rtb.CopyPixels(buffer, w * 4, 0);

            var histogram = new Dictionary<string, int>();
            for (var i = 0; i < buffer.Length; i += 4)
            {
                var key = $"#{buffer[i + 2]:X2}{buffer[i + 1]:X2}{buffer[i]:X2}";
                histogram[key] = histogram.TryGetValue(key, out var c) ? c + 1 : 1;
            }

            var total = w * h;
            var background = histogram.OrderByDescending(kv => kv.Value).First().Value;
            return (total - background) * 100.0 / total;
        }
        catch { return 0; }
    }

    public static IEnumerable<T> FindAll<T>(DependencyObject root) where T : DependencyObject
    {
        var result = new List<T>();
        Walk(root, fe => { if (fe is T t) result.Add(t); });
        return result;
    }

    private static string Trim(string s) => s.Length <= 26 ? s : s.Substring(0, 26) + "…";

    public static string SampleColors(Visual root)
    {
        try
        {
            var fe = (FrameworkElement)root;
            var w = (int)Math.Max(1, fe.ActualWidth);
            var h = (int)Math.Max(1, fe.ActualHeight);
            var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(root);

            var buffer = new byte[w * h * 4];
            rtb.CopyPixels(buffer, w * 4, 0);

            var hist = new Dictionary<string, int>();
            for (var i = 0; i < buffer.Length; i += 4)
            {
                var key = $"#{buffer[i + 2]:X2}{buffer[i + 1]:X2}{buffer[i]:X2}";
                hist[key] = hist.TryGetValue(key, out var c) ? c + 1 : 1;
            }

            return string.Join(", ", hist.OrderByDescending(kv => kv.Value).Take(5)
                .Select(kv => $"{kv.Key} {kv.Value * 100.0 / (w * h):0.0}%"));
        }
        catch (Exception ex) { return "采样失败: " + ex.Message; }
    }

    private static void Walk(DependencyObject node, Action<FrameworkElement> visit)
    {
        if (node is FrameworkElement fe) visit(fe);
        var count = VisualTreeHelper.GetChildrenCount(node);
        for (var i = 0; i < count; i++) Walk(VisualTreeHelper.GetChild(node, i), visit);
    }
}
