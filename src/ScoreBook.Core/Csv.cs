using System.Globalization;
using System.Text;

namespace ScoreBook.Core;

/// <summary>扁平 CSV 导入导出：一行一科目，Excel 可直接打开。</summary>
public static class Csv
{
    public static readonly string[] Headers =
    {
        "考试名称", "考试日期", "考试类型", "备注", "科目", "得分", "总分",
        "班级排名", "班级人数", "年级排名", "年级人数", "是否赋分",
        "赋分得分", "赋分总分", "赋分班级排名", "赋分年级排名",
        "班级均分", "年级均分", "得分率"
    };

    public static string Export(ScoreBookData data)
    {
        var sb = new StringBuilder();
        sb.AppendLine(string.Join(",", Headers.Select(Escape)));

        foreach (var exam in data.Exams)
        {
            if (exam.Subjects.Count == 0)
            {
                sb.AppendLine(string.Join(",", new[]
                {
                    Escape(exam.Name), Escape(exam.Date?.ToString("yyyy-MM-dd") ?? ""), Escape(exam.Kind),
                    Escape(exam.Note), "", "", "", "", "", "", "", "", "", "", "", "", "", "", ""
                }));
                continue;
            }

            foreach (var s in exam.Subjects)
            {
                sb.AppendLine(string.Join(",", new[]
                {
                    Escape(exam.Name),
                    Escape(exam.Date?.ToString("yyyy-MM-dd") ?? ""),
                    Escape(exam.Kind),
                    Escape(exam.Note),
                    Escape(s.Subject),
                    Escape(s.Score?.ToString(CultureInfo.InvariantCulture) ?? ""),
                    Escape(s.FullScore?.ToString(CultureInfo.InvariantCulture) ?? ""),
                    Escape(s.ClassRank?.ToString() ?? ""),
                    Escape(s.ClassSize?.ToString() ?? ""),
                    Escape(s.GradeRank?.ToString() ?? ""),
                    Escape(s.GradeSize?.ToString() ?? ""),
                    Escape(s.IsRated switch { true => "是", false => "否", _ => "" }),
                    Escape(s.RatedScore?.ToString(CultureInfo.InvariantCulture) ?? ""),
                    Escape(s.RatedFullScore?.ToString(CultureInfo.InvariantCulture) ?? ""),
                    Escape(s.RatedClassRank?.ToString() ?? ""),
                    Escape(s.RatedGradeRank?.ToString() ?? ""),
                    Escape(s.ClassAverage?.ToString(CultureInfo.InvariantCulture) ?? ""),
                    Escape(s.GradeAverage?.ToString(CultureInfo.InvariantCulture) ?? ""),
                    Escape(Meta.Rate(s.ScoreRate))
                }));
            }
        }

        return sb.ToString();
    }

    public static void ExportToFile(string path, ScoreBookData data)
        => File.WriteAllText(path, Export(data), new UTF8Encoding(true));

    public sealed class ImportResult
    {
        public List<Exam> Exams { get; } = new();
        public List<string> Errors { get; } = new();
        public int RowCount { get; set; }
    }

    public static ImportResult Import(string text)
    {
        var result = new ImportResult();
        var rows = Parse(text);
        if (rows.Count == 0) { result.Errors.Add("文件为空"); return result; }

        var header = rows[0];
        var map = new Dictionary<string, int>();
        for (var i = 0; i < header.Count; i++)
        {
            var key = header[i].Trim();
            if (!string.IsNullOrEmpty(key) && !map.ContainsKey(key)) map[key] = i;
        }

        if (!map.ContainsKey("科目") && !map.ContainsKey("考试名称"))
        {
            result.Errors.Add("缺少表头：至少需要「考试名称」或「科目」列");
            return result;
        }

        string Cell(List<string> row, string name)
        {
            if (!map.TryGetValue(name, out var idx)) return "";
            return idx < row.Count ? row[idx].Trim() : "";
        }

        var byExam = new Dictionary<string, Exam>(StringComparer.Ordinal);

        for (var r = 1; r < rows.Count; r++)
        {
            var row = rows[r];
            if (row.All(string.IsNullOrWhiteSpace)) continue;
            result.RowCount++;

            var examName = Cell(row, "考试名称");
            var dateText = Cell(row, "考试日期");
            var kind = Cell(row, "考试类型");
            var note = Cell(row, "备注");
            var key = examName + "|" + dateText;

            if (!byExam.TryGetValue(key, out var exam))
            {
                exam = new Exam
                {
                    Name = examName,
                    Kind = kind,
                    Note = note,
                    Date = DateTime.TryParse(dateText, CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)
                        ? d : (DateTime.TryParse(dateText, out var d2) ? d2 : null)
                };
                byExam[key] = exam;
                result.Exams.Add(exam);
            }

            var subject = Cell(row, "科目");
            var hasAny = new[]
            {
                subject, Cell(row, "得分"), Cell(row, "总分"), Cell(row, "班级排名"), Cell(row, "年级排名"),
                Cell(row, "赋分得分"), Cell(row, "班级均分"), Cell(row, "年级均分")
            }.Any(v => v.Length > 0);
            if (!hasAny) continue;

            if (exam.Subjects.Count >= Exam.MaxSubjects)
            {
                result.Errors.Add($"第 {r + 1} 行：考试「{examName}」已满 {Exam.MaxSubjects} 门科目，已忽略");
                continue;
            }

            exam.Subjects.Add(new SubjectEntry
            {
                Subject = subject,
                Score = Num(Cell(row, "得分")),
                FullScore = Num(Cell(row, "总分")),
                ClassRank = Int(Cell(row, "班级排名")),
                ClassSize = Int(Cell(row, "班级人数")),
                GradeRank = Int(Cell(row, "年级排名")),
                GradeSize = Int(Cell(row, "年级人数")),
                IsRated = Cell(row, "是否赋分") switch { "是" or "true" or "TRUE" or "1" => true, "否" or "false" or "FALSE" or "0" => false, _ => null },
                RatedScore = Num(Cell(row, "赋分得分")),
                RatedFullScore = Num(Cell(row, "赋分总分")),
                RatedClassRank = Int(Cell(row, "赋分班级排名")),
                RatedGradeRank = Int(Cell(row, "赋分年级排名")),
                ClassAverage = Num(Cell(row, "班级均分")),
                GradeAverage = Num(Cell(row, "年级均分"))
            });
        }

        foreach (var e in result.Exams) e.RefreshAll();
        return result;
    }

    private static decimal? Num(string s)
        => decimal.TryParse(s, NumberStyles.Any, CultureInfo.InvariantCulture, out var v) ? v
            : decimal.TryParse(s, out v) ? v : null;

    private static int? Int(string s)
        => int.TryParse(s, NumberStyles.Any, CultureInfo.InvariantCulture, out var v) ? v
            : int.TryParse(s, out v) ? v : null;

    private static string Escape(string? v)
    {
        v ??= "";
        if (v.IndexOfAny(new[] { ',', '"', '\n', '\r' }) < 0) return v;
        return "\"" + v.Replace("\"", "\"\"") + "\"";
    }

    private static List<List<string>> Parse(string text)
    {
        var rows = new List<List<string>>();
        var row = new List<string>();
        var sb = new StringBuilder();
        var inQuotes = false;

        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (inQuotes)
            {
                if (c == '"')
                {
                    if (i + 1 < text.Length && text[i + 1] == '"') { sb.Append('"'); i++; }
                    else inQuotes = false;
                }
                else sb.Append(c);
                continue;
            }

            switch (c)
            {
                case '"':
                    inQuotes = true;
                    break;
                case ',':
                    row.Add(sb.ToString());
                    sb.Clear();
                    break;
                case '\r':
                    break;
                case '\n':
                    row.Add(sb.ToString());
                    sb.Clear();
                    rows.Add(row);
                    row = new List<string>();
                    break;
                default:
                    sb.Append(c);
                    break;
            }
        }

        if (sb.Length > 0 || row.Count > 0)
        {
            row.Add(sb.ToString());
            rows.Add(row);
        }

        return rows;
    }
}
