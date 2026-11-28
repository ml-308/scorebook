using System.Text;
using ScoreBook.Core;

namespace ScoreBook.App.Infra;

/// <summary>成绩面板里数字/日期的输入规则：拦住非法字符，并把全角数字转成半角。</summary>
public static class InputFormat
{
    private static readonly HashSet<string> IntegerPaths = new(StringComparer.Ordinal)
    {
        "ClassRank", "ClassSize", "GradeRank", "GradeSize", "RatedClassRank", "RatedGradeRank"
    };

    private static readonly HashSet<string> DecimalPaths = new(StringComparer.Ordinal)
    {
        "Score", "FullScore", "RatedScore", "RatedFullScore", "ClassAverage", "GradeAverage"
    };

    public static bool IsIntegerField(string? path) => path is not null && IntegerPaths.Contains(path);
    public static bool IsDecimalField(string? path) => path is not null && DecimalPaths.Contains(path);
    public static bool IsNumberField(string? path) => IsIntegerField(path) || IsDecimalField(path);

    /// <summary>把全角数字、全角小数点换成半角，去掉换行与空白。</summary>
    public static string Normalize(string? text)
    {
        if (string.IsNullOrEmpty(text)) return "";
        var sb = new StringBuilder(text.Length);
        foreach (var ch in text)
        {
            if (ch is '\r' or '\n' or '\t' or ' ') continue;
            if (ch is >= '０' and <= '９') { sb.Append((char)('0' + (ch - '０'))); continue; }
            if (ch == '．') { sb.Append('.'); continue; }
            sb.Append(ch);
        }
        return sb.ToString();
    }

    /// <summary>是否是合法的成绩数字（空串也算合法，代表留空）。</summary>
    public static bool IsValidNumber(string text, bool integer)
    {
        if (text.Length == 0) return true;
        if (integer)
        {
            if (text.Length > 7) return false;
            foreach (var ch in text) if (ch < '0' || ch > '9') return false;
            return true;
        }

        if (text.Length > 10) return false;
        var dots = 0;
        var digits = 0;
        foreach (var ch in text)
        {
            if (ch == '.')
            {
                if (++dots > 1) return false;
                continue;
            }
            if (ch < '0' || ch > '9') return false;
            digits++;
        }
        return digits > 0;
    }

    /// <summary>失焦时把 "012" 收成 "12"、"12." 收成 "12"、" 12 " 收成 "12"。</summary>
    public static string Tidy(string text, bool integer)
    {
        var t = Normalize(text);
        if (t.Length == 0) return t;

        if (t.EndsWith('.')) t = t.TrimEnd('.');

        var dot = t.IndexOf('.');
        var head = dot >= 0 ? t[..dot] : t;
        var tail = dot >= 0 ? t[(dot + 1)..] : "";

        head = head.TrimStart('0');
        if (head.Length == 0) head = dot >= 0 ? "0" : "";

        if (integer) return head.Length == 0 ? "" : head;
        return dot >= 0 ? head + "." + tail : head;
    }
}
