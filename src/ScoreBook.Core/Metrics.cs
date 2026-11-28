using System.Globalization;

namespace ScoreBook.Core;

/// <summary>派生指标计算与统一的空值显示（"—"）。</summary>
public static class Metrics
{
    public const string Dash = "—";

    public static decimal? Rate(decimal? score, decimal? full)
        => score.HasValue && full.HasValue && full.Value > 0
            ? Math.Round(score.Value / full.Value * 100m, 1)
            : null;

    public static double? Percentile(int? rank, int? size)
        => rank is > 0 && size is > 0 ? Math.Round((double)rank.Value / size.Value * 100d, 1) : null;
}

public static class Meta
{
    public static string Num(decimal? v) => v.HasValue ? v.Value.ToString("0.##", CultureInfo.InvariantCulture) : Metrics.Dash;
    public static string Num(int? v) => v.HasValue ? v.Value.ToString(CultureInfo.InvariantCulture) : Metrics.Dash;

    public static string Rate(decimal? v) => v.HasValue ? v.Value.ToString("0.0", CultureInfo.InvariantCulture) + "%" : Metrics.Dash;

    public static string Rank(int? rank, int? size)
    {
        if (!rank.HasValue) return Metrics.Dash;
        return size.HasValue ? $"{rank.Value}/{size.Value}" : rank.Value.ToString(CultureInfo.InvariantCulture);
    }

    public static string Percent(int? rank, int? size)
    {
        var p = Metrics.Percentile(rank, size);
        return p.HasValue ? $"前 {p.Value:0.0}%" : Metrics.Dash;
    }

    public static string Diff(decimal? value, decimal? average)
    {
        if (!value.HasValue || !average.HasValue) return Metrics.Dash;
        var d = value.Value - average.Value;
        var sign = d > 0 ? "+" : "";
        return sign + d.ToString("0.##", CultureInfo.InvariantCulture);
    }

    public static bool IsEmpty(string? s) => string.IsNullOrWhiteSpace(s);
}
