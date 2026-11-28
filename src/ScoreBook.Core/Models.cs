using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.Json.Serialization;

namespace ScoreBook.Core;

public abstract class ObservableObject : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    protected bool Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        OnPropertyChanged(name);
        return true;
    }

    public void OnPropertyChanged([CallerMemberName] string? name = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

/// <summary>单科成绩记录：所有字段均可为空。</summary>
public sealed class SubjectEntry : ObservableObject
{
    private string _id = Guid.NewGuid().ToString("N");
    private string _subject = "";
    private decimal? _score;
    private decimal? _fullScore;
    private int? _classRank;
    private int? _classSize;
    private int? _gradeRank;
    private int? _gradeSize;
    private bool? _isRated;
    private decimal? _ratedScore;
    private decimal? _ratedFullScore;
    private int? _ratedClassRank;
    private int? _ratedGradeRank;
    private decimal? _classAverage;
    private decimal? _gradeAverage;

    public string Id { get => _id; set => Set(ref _id, value); }

    public string Subject
    {
        get => _subject;
        set { if (Set(ref _subject, value)) { OnPropertyChanged(nameof(DisplaySubject)); OnPropertyChanged(nameof(IsEmptySubject)); } }
    }

    public decimal? Score { get => _score; set { if (Set(ref _score, value)) Refresh(); } }
    public decimal? FullScore { get => _fullScore; set { if (Set(ref _fullScore, value)) Refresh(); } }
    public int? ClassRank { get => _classRank; set { if (Set(ref _classRank, value)) Refresh(); } }
    public int? ClassSize { get => _classSize; set { if (Set(ref _classSize, value)) Refresh(); } }
    public int? GradeRank { get => _gradeRank; set { if (Set(ref _gradeRank, value)) Refresh(); } }
    public int? GradeSize { get => _gradeSize; set { if (Set(ref _gradeSize, value)) Refresh(); } }

    public bool? IsRated
    {
        get => _isRated;
        set { if (Set(ref _isRated, value)) { Refresh(); OnPropertyChanged(nameof(RatedStateText)); } }
    }

    public decimal? RatedScore { get => _ratedScore; set { if (Set(ref _ratedScore, value)) Refresh(); } }
    public decimal? RatedFullScore { get => _ratedFullScore; set { if (Set(ref _ratedFullScore, value)) Refresh(); } }
    public int? RatedClassRank { get => _ratedClassRank; set { if (Set(ref _ratedClassRank, value)) Refresh(); } }
    public int? RatedGradeRank { get => _ratedGradeRank; set { if (Set(ref _ratedGradeRank, value)) Refresh(); } }
    public decimal? ClassAverage { get => _classAverage; set { if (Set(ref _classAverage, value)) Refresh(); } }
    public decimal? GradeAverage { get => _gradeAverage; set { if (Set(ref _gradeAverage, value)) Refresh(); } }

    // ---------- 派生（只读，不落盘） ----------

    private bool _isExpanded;

    /// <summary>界面展开状态（仅 UI，不落盘）。</summary>
    [JsonIgnore] public bool IsExpanded { get => _isExpanded; set => Set(ref _isExpanded, value); }

    [JsonIgnore] public string DisplaySubject => string.IsNullOrWhiteSpace(Subject) ? "未命名科目" : Subject;
    [JsonIgnore] public bool IsEmptySubject => string.IsNullOrWhiteSpace(Subject);

    [JsonIgnore] public decimal? ScoreRate => Metrics.Rate(Score, FullScore);
    [JsonIgnore] public decimal? RatedRate => Metrics.Rate(RatedScore, RatedFullScore ?? FullScore);

    [JsonIgnore] public string ScoreRateText => Meta.Rate(ScoreRate);
    [JsonIgnore] public string RatedRateText => Meta.Rate(RatedRate);

    [JsonIgnore] public string ScoreText => Score.HasValue && FullScore.HasValue
        ? $"{Meta.Num(Score)} / {Meta.Num(FullScore)}"
        : Score.HasValue ? Meta.Num(Score) : (FullScore.HasValue ? $"— / {Meta.Num(FullScore)}" : "—");

    [JsonIgnore] public string ClassRankText => Meta.Rank(ClassRank, ClassSize);
    [JsonIgnore] public string GradeRankText => Meta.Rank(GradeRank, GradeSize);
    [JsonIgnore] public string RatedClassRankText => Meta.Rank(RatedClassRank, ClassSize);
    [JsonIgnore] public string RatedGradeRankText => Meta.Rank(RatedGradeRank, GradeSize);

    [JsonIgnore] public string ClassPercentText => Meta.Percent(ClassRank, ClassSize);
    [JsonIgnore] public string GradePercentText => Meta.Percent(GradeRank, GradeSize);

    [JsonIgnore] public string VsClassAvgText => Meta.Diff(Score, ClassAverage);
    [JsonIgnore] public string VsGradeAvgText => Meta.Diff(Score, GradeAverage);
    [JsonIgnore] public bool VsClassAvgAbove => Score.HasValue && ClassAverage.HasValue && Score > ClassAverage;

    [JsonIgnore] public string RatedStateText => IsRated switch { true => "赋分", false => "原始分", _ => "未设置" };
    [JsonIgnore] public bool HasRatedData => IsRated == true || RatedScore.HasValue || RatedClassRank.HasValue || RatedGradeRank.HasValue;

    [JsonIgnore] public string ClassAverageText => Meta.Num(ClassAverage);
    [JsonIgnore] public string GradeAverageText => Meta.Num(GradeAverage);

    /// <summary>软提示：不阻止保存，只在编辑面板中提示。</summary>
    [JsonIgnore]
    public string Warning
    {
        get
        {
            if (Score.HasValue && FullScore.HasValue && FullScore.Value > 0 && Score > FullScore) return "得分高于总分";
            if (ClassRank.HasValue && ClassSize.HasValue && ClassSize > 0 && ClassRank > ClassSize) return "班级排名超出班级人数";
            if (GradeRank.HasValue && GradeSize.HasValue && GradeSize > 0 && GradeRank > GradeSize) return "年级排名超出年级人数";
            if (IsRated == false && HasRatedData) return "已标记为非赋分科目，但仍填写了赋分数据";
            if (ClassAverage.HasValue && FullScore.HasValue && ClassAverage > FullScore) return "班级均分高于总分";
            if (GradeAverage.HasValue && FullScore.HasValue && GradeAverage > FullScore) return "年级均分高于总分";
            return "";
        }
    }

    [JsonIgnore] public bool HasWarning => Warning.Length > 0;

    private void Refresh()
    {
        OnPropertyChanged(nameof(ScoreText));
        OnPropertyChanged(nameof(ScoreRate));
        OnPropertyChanged(nameof(ScoreRateText));
        OnPropertyChanged(nameof(RatedRate));
        OnPropertyChanged(nameof(RatedRateText));
        OnPropertyChanged(nameof(ClassRankText));
        OnPropertyChanged(nameof(GradeRankText));
        OnPropertyChanged(nameof(ClassPercentText));
        OnPropertyChanged(nameof(GradePercentText));
        OnPropertyChanged(nameof(VsClassAvgText));
        OnPropertyChanged(nameof(VsGradeAvgText));
        OnPropertyChanged(nameof(VsClassAvgAbove));
        OnPropertyChanged(nameof(ClassAverageText));
        OnPropertyChanged(nameof(GradeAverageText));
        OnPropertyChanged(nameof(HasRatedData));
        OnPropertyChanged(nameof(Warning));
        OnPropertyChanged(nameof(HasWarning));
    }

    public SubjectEntry Clone() => new()
    {
        Id = Id, Subject = Subject, Score = Score, FullScore = FullScore,
        ClassRank = ClassRank, ClassSize = ClassSize, GradeRank = GradeRank, GradeSize = GradeSize,
        IsRated = IsRated, RatedScore = RatedScore, RatedFullScore = RatedFullScore,
        RatedClassRank = RatedClassRank, RatedGradeRank = RatedGradeRank,
        ClassAverage = ClassAverage, GradeAverage = GradeAverage,
        IsExpanded = IsExpanded
    };
}

/// <summary>一次考试：最多 9 门科目。</summary>
public sealed class Exam : ObservableObject
{
    public const int MaxSubjects = 9;

    private string _id = Guid.NewGuid().ToString("N");
    private string _name = "";
    private DateTime? _date;
    private string _kind = "";
    private string _note = "";
    private ObservableCollection<SubjectEntry> _subjects = new();

    public string Id { get => _id; set => Set(ref _id, value); }

    public string Name
    {
        get => _name;
        set { if (Set(ref _name, value)) OnPropertyChanged(nameof(DisplayName)); }
    }

    public DateTime? Date
    {
        get => _date;
        set { if (Set(ref _date, value)) { OnPropertyChanged(nameof(DateText)); OnPropertyChanged(nameof(DateInput)); OnPropertyChanged(nameof(DateInputInvalid)); } }
    }

    private string? _dateRaw;

    /// <summary>界面输入用：接受 2026-11-08 / 2026/11/8 / 20261108，无法解析时标记为无效但保留原文。</summary>
    [JsonIgnore]
    public string DateInput
    {
        get => _dateRaw ?? (Date.HasValue ? Date.Value.ToString("yyyy-MM-dd") : "");
        set
        {
            _dateRaw = value;
            var text = (value ?? "").Trim();
            if (text.Length == 0) { Date = null; OnPropertyChanged(); OnPropertyChanged(nameof(DateInputInvalid)); return; }

            var formats = new[] { "yyyy-MM-dd", "yyyy-M-d", "yyyy/M/d", "yyyy/MM/dd", "yyyyMMdd", "yyyy.MM.dd", "yyyy.M.d" };
            if (DateTime.TryParseExact(text, formats, System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.None, out var parsed))
            {
                Date = parsed;
            }
            OnPropertyChanged();
            OnPropertyChanged(nameof(DateInputInvalid));
        }
    }

    [JsonIgnore]
    public bool DateInputInvalid
    {
        get
        {
            var text = (_dateRaw ?? "").Trim();
            if (text.Length == 0) return false;
            var formats = new[] { "yyyy-MM-dd", "yyyy-M-d", "yyyy/M/d", "yyyy/MM/dd", "yyyyMMdd", "yyyy.MM.dd", "yyyy.M.d" };
            return !DateTime.TryParseExact(text, formats, System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.None, out _);
        }
    }

    public string Kind { get => _kind; set => Set(ref _kind, value); }
    public string Note { get => _note; set => Set(ref _note, value); }

    public ObservableCollection<SubjectEntry> Subjects
    {
        get => _subjects;
        set { if (Set(ref _subjects, value)) RefreshAll(); }
    }

    private bool _isExpanded = true;

    /// <summary>界面展开状态（仅 UI，不落盘）。</summary>
    [JsonIgnore] public bool IsExpanded { get => _isExpanded; set => Set(ref _isExpanded, value); }

    [JsonIgnore] public string DisplayName => string.IsNullOrWhiteSpace(Name) ? "未命名考试" : Name;
    [JsonIgnore] public string DateText => Date.HasValue ? Date.Value.ToString("yyyy-MM-dd") : "未记录日期";
    [JsonIgnore] public string KindText => string.IsNullOrWhiteSpace(Kind) ? "未分类" : Kind;
    [JsonIgnore] public int SubjectCount => Subjects?.Count ?? 0;
    [JsonIgnore] public bool IsFull => SubjectCount >= MaxSubjects;
    [JsonIgnore] public string CountText => $"{SubjectCount}/{MaxSubjects} 门";

    [JsonIgnore] public decimal? ScoreSum => Subjects?.Where(s => s.Score.HasValue).Sum(s => s.Score!.Value) is var v && Subjects?.Any(s => s.Score.HasValue) == true ? v : (decimal?)null;
    [JsonIgnore] public decimal? FullSum => Subjects?.Where(s => s.Score.HasValue && s.FullScore.HasValue).Sum(s => s.FullScore!.Value) is var v && Subjects?.Any(s => s.Score.HasValue && s.FullScore.HasValue) == true ? v : (decimal?)null;
    [JsonIgnore] public decimal? OverallRate => Metrics.Rate(ScoreSum, FullSum);
    [JsonIgnore] public string OverallRateText => Meta.Rate(OverallRate);
    [JsonIgnore] public bool HasRate => OverallRate.HasValue;

    [JsonIgnore] public string SumText => ScoreSum.HasValue
        ? (FullSum.HasValue ? $"{Meta.Num(ScoreSum)} / {Meta.Num(FullSum)}" : Meta.Num(ScoreSum))
        : "—";

    [JsonIgnore] public string NotePreview => string.IsNullOrWhiteSpace(Note) ? "" : Note;

    public void RefreshAll()
    {
        OnPropertyChanged(nameof(SubjectCount));
        OnPropertyChanged(nameof(IsFull));
        OnPropertyChanged(nameof(CountText));
        OnPropertyChanged(nameof(ScoreSum));
        OnPropertyChanged(nameof(FullSum));
        OnPropertyChanged(nameof(OverallRate));
        OnPropertyChanged(nameof(OverallRateText));
        OnPropertyChanged(nameof(HasRate));
        OnPropertyChanged(nameof(SumText));
    }

    public Exam Clone()
    {
        var e = new Exam { Id = Id, Name = Name, Date = Date, Kind = Kind, Note = Note };
        e.Subjects = new ObservableCollection<SubjectEntry>(Subjects.Select(s => s.Clone()));
        return e;
    }

    public Exam DeepCopy(Exam src) => src.Clone();
}

public sealed class ScoreBookData : ObservableObject
{
    private int _schemaVersion = 1;
    private string _app = "ScoreBook/1.0";
    private DateTimeOffset _createdAt = DateTimeOffset.Now;
    private DateTimeOffset _updatedAt = DateTimeOffset.Now;
    private ObservableCollection<Exam> _exams = new();

    public int SchemaVersion { get => _schemaVersion; set => Set(ref _schemaVersion, value); }
    public string App { get => _app; set => Set(ref _app, value); }
    public DateTimeOffset CreatedAt { get => _createdAt; set => Set(ref _createdAt, value); }
    public DateTimeOffset UpdatedAt { get => _updatedAt; set => Set(ref _updatedAt, value); }

    public ObservableCollection<Exam> Exams
    {
        get => _exams;
        set { if (Set(ref _exams, value)) OnPropertyChanged(nameof(ExamCount)); }
    }

    [JsonIgnore] public int ExamCount => Exams?.Count ?? 0;
    [JsonIgnore] public int SubjectCount => Exams?.Sum(e => e.Subjects?.Count ?? 0) ?? 0;
}
