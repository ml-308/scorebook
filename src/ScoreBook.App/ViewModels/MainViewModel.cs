using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
using ScoreBook.App.Controls;
using ScoreBook.App.Infra;
using ScoreBook.App.Services;
using ScoreBook.Core;

namespace ScoreBook.App.ViewModels;

public sealed class MainViewModel : ObservableObject
{
    private readonly DispatcherTimer _autosave;
    private readonly DispatcherTimer _toastTimer;
    private readonly Stack<string> _undo = new();

    private ScoreBookData _data = new();
    private string _filePath;
    private string _saveState = "已就绪";
    private string _currentPage = "dashboard";
    private string _searchText = "";
    private string _sortKey = "date";
    private bool _isDirty;

    private Exam? _editingExam;
    private bool _isPanelOpen;
    private bool _isNewExam;
    private int _editingIndex = -1;

    private string _toastText = "";
    private bool _toastVisible;
    private bool _toastIsError;

    private string _themeMode = "system";
    private bool _backupEnabled = true;
    private string _rateMode = "raw";

    public MainViewModel()
    {
        _filePath = string.IsNullOrWhiteSpace(App.Settings.LastFilePath) ? Paths.DefaultBookPath() : App.Settings.LastFilePath;
        _themeMode = App.Settings.Theme;
        _backupEnabled = App.Settings.BackupEnabled;

        _autosave = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(600) };
        _autosave.Tick += (_, _) => { _autosave.Stop(); SaveNow(); };

        _toastTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        _toastTimer.Tick += (_, _) => { _toastTimer.Stop(); ToastVisible = false; };

        NewExamCommand = new RelayCommand(NewExam);
        EditExamCommand = new RelayCommand(p => { if (p is Exam e) StartEdit(e); });
        DeleteExamCommand = new RelayCommand(p => { if (p is Exam e) DeleteExam(e); });
        SaveEditCommand = new RelayCommand(SaveEdit, () => EditingExam is not null);
        CancelEditCommand = new RelayCommand(ClosePanel);
        AddSubjectCommand = new RelayCommand(AddSubject, () => EditingExam is not null && !EditingExam.IsFull);
        RemoveSubjectCommand = new RelayCommand(p => { if (p is SubjectEntry s) RemoveSubject(s); });
        UndoCommand = new RelayCommand(Undo, () => _undo.Count > 0);
        SaveNowCommand = new RelayCommand(SaveNow);
        SetPageCommand = new RelayCommand(p => CurrentPage = p?.ToString() ?? "dashboard");
        SetThemeCommand = new RelayCommand(p => ApplyTheme(p?.ToString() ?? "system"));
        SetRateModeCommand = new RelayCommand(p => { RateMode = p?.ToString() ?? "raw"; RefreshDerived(); });
        ChangeLocationCommand = new RelayCommand(ChangeLocation);
        OpenFileCommand = new RelayCommand(OpenFile);
        NewFileCommand = new RelayCommand(NewFile);
        OpenFolderCommand = new RelayCommand(OpenFolder);
        OpenRecentCommand = new RelayCommand(p => OpenPath(p?.ToString()));
        ExportJsonCommand = new RelayCommand(ExportJson);
        ExportCsvCommand = new RelayCommand(ExportCsv);
        ImportCsvCommand = new RelayCommand(ImportCsv);
        ToggleBackupCommand = new RelayCommand(_ => { BackupEnabled = !BackupEnabled; });
        SearchClearCommand = new RelayCommand(() => SearchText = "");
        CheckUpdateCommand = new RelayCommand(CheckUpdate, () => !IsCheckingUpdate);
        OpenReleaseCommand = new RelayCommand(() => UpdateService.OpenUrl(
            string.IsNullOrEmpty(_releaseUrl) ? "https://github.com/" + UpdateService.RepoOwner + "/" + UpdateService.RepoName + "/releases" : _releaseUrl));
        OpenDownloadCommand = new RelayCommand(() => UpdateService.OpenUrl(
            string.IsNullOrEmpty(_downloadUrl) ? "https://github.com/" + UpdateService.RepoOwner + "/" + UpdateService.RepoName + "/releases/latest" : _downloadUrl));
        SetSortCommand = new RelayCommand(p => SortKey = p?.ToString() ?? "date");

        LoadFromDisk(_filePath);
    }

    // ---------------- 基础状态 ----------------

    public ObservableCollection<Exam> Exams { get; } = new();
    public ObservableCollection<Exam> FilteredExams { get; } = new();
    public ObservableCollection<Exam> RecentExams { get; } = new();
    public ObservableCollection<string> RecentFiles { get; } = new();
    public ObservableCollection<ChartSeries> RateSeries { get; } = new();
    public ObservableCollection<ChartSeries> RankSeries { get; } = new();
    public ObservableCollection<BarItem> SubjectBars { get; } = new();

    public string FilePath
    {
        get => _filePath;
        private set { if (Set(ref _filePath, value)) { OnPropertyChanged(nameof(FileFolder)); OnPropertyChanged(nameof(FileName)); } }
    }

    public string FileFolder => System.IO.Path.GetDirectoryName(FilePath) ?? "";
    public string FileName => System.IO.Path.GetFileName(FilePath);

    public string SaveState { get => _saveState; private set => Set(ref _saveState, value); }

    public string CurrentPage
    {
        get => _currentPage;
        set { if (Set(ref _currentPage, value)) OnPropertyChanged(nameof(PageTitle)); }
    }

    public string PageTitle => CurrentPage switch
    {
        "records" => "成绩记录",
        "trends" => "趋势分析",
        "settings" => "设置",
        _ => "总览"
    };

    public string SearchText
    {
        get => _searchText;
        set { if (Set(ref _searchText, value)) { RebuildList(); OnPropertyChanged(nameof(HasSearch)); } }
    }

    public bool HasSearch => !string.IsNullOrWhiteSpace(SearchText);

    public string SortKey
    {
        get => _sortKey;
        set { if (Set(ref _sortKey, value)) RebuildList(); }
    }

    public string RateMode
    {
        get => _rateMode;
        private set => Set(ref _rateMode, value);
    }

    public string ThemeMode
    {
        get => _themeMode;
        private set => Set(ref _themeMode, value);
    }

    public bool BackupEnabled
    {
        get => _backupEnabled;
        private set { if (Set(ref _backupEnabled, value)) { App.Settings.BackupEnabled = value; OnPropertyChanged(nameof(BackupText)); } }
    }

    public string BackupText => BackupEnabled ? "已开启 · 保留 10 份" : "已关闭";

    public string ToastText { get => _toastText; private set => Set(ref _toastText, value); }
    public bool ToastVisible { get => _toastVisible; private set => Set(ref _toastVisible, value); }
    public bool ToastIsError { get => _toastIsError; private set => Set(ref _toastIsError, value); }

    public int ExamCount => Exams.Count;
    public int SubjectCount => Exams.Sum(e => e.Subjects.Count);
    public string ExamCountText => ExamCount.ToString();
    public string SubjectCountText => SubjectCount.ToString();
    public bool HasExams => Exams.Count > 0;
    public bool HasNoExams => Exams.Count == 0;

    public string LatestRateText
    {
        get
        {
            var last = OrderedByDate().LastOrDefault(e => e.OverallRate.HasValue);
            return last is null ? "—" : Meta.Rate(last.OverallRate);
        }
    }

    public string LatestExamName
    {
        get
        {
            var last = OrderedByDate().LastOrDefault();
            return last is null ? "还没有考试记录" : last.DisplayName + " · " + last.DateText;
        }
    }

    public string AverageRateText
    {
        get
        {
            var rates = OrderedByDate().Where(e => e.OverallRate.HasValue).Select(e => e.OverallRate!.Value).ToList();
            return rates.Count == 0 ? "—" : Meta.Rate(Math.Round(rates.Average(), 1));
        }
    }

    public string AverageRankText
    {
        get
        {
            var parts = Exams.SelectMany(e => e.Subjects)
                .Where(s => s.GradeRank.HasValue && s.GradeSize is > 0)
                .Select(s => (double)s.GradeRank!.Value / s.GradeSize!.Value * 100).ToList();
            return parts.Count == 0 ? "—" : $"前 {Math.Round(parts.Average(), 1):0.0}%";
        }
    }

    public string DataSizeText
    {
        get
        {
            try { return File.Exists(FilePath) ? SizeText(new FileInfo(FilePath).Length) : "尚未写入文件"; }
            catch { return "—"; }
        }
    }

    public bool CanUndo => _undo.Count > 0;
    public string UndoText => _undo.Count > 0 ? $"可撤销 {_undo.Count} 步" : "无可撤销操作";

    // ---------------- 命令 ----------------

    public RelayCommand NewExamCommand { get; }
    public RelayCommand EditExamCommand { get; }
    public RelayCommand DeleteExamCommand { get; }
    public RelayCommand SaveEditCommand { get; }
    public RelayCommand CancelEditCommand { get; }
    public RelayCommand AddSubjectCommand { get; }
    public RelayCommand RemoveSubjectCommand { get; }
    public RelayCommand UndoCommand { get; }
    public RelayCommand SaveNowCommand { get; }
    public RelayCommand SetPageCommand { get; }
    public RelayCommand SetThemeCommand { get; }
    public RelayCommand SetRateModeCommand { get; }
    public RelayCommand ChangeLocationCommand { get; }
    public RelayCommand OpenFileCommand { get; }
    public RelayCommand NewFileCommand { get; }
    public RelayCommand OpenFolderCommand { get; }
    public RelayCommand OpenRecentCommand { get; }
    public RelayCommand ExportJsonCommand { get; }
    public RelayCommand ExportCsvCommand { get; }
    public RelayCommand ImportCsvCommand { get; }
    public RelayCommand ToggleBackupCommand { get; }
    public RelayCommand SearchClearCommand { get; }
    public RelayCommand SetSortCommand { get; }
    public RelayCommand CheckUpdateCommand { get; }
    public RelayCommand OpenReleaseCommand { get; }
    public RelayCommand OpenDownloadCommand { get; }

    // ---------------- 编辑面板 ----------------

    public Exam? EditingExam
    {
        get => _editingExam;
        private set { if (Set(ref _editingExam, value)) { OnPropertyChanged(nameof(PanelTitle)); OnPropertyChanged(nameof(SubjectHint)); } }
    }

    public bool IsPanelOpen
    {
        get => _isPanelOpen;
        private set => Set(ref _isPanelOpen, value);
    }

    public string PanelTitle => _isNewExam ? "新建考试" : "编辑考试";
    public string SubjectHint => EditingExam is null ? "" : $"已录入 {EditingExam.SubjectCount} / {Exam.MaxSubjects} 门科目";
    public bool SubjectLimitReached => EditingExam?.IsFull == true;

    public string[] SubjectPresets { get; } = { "语文", "数学", "外语", "物理", "化学", "生物", "政治", "历史", "地理", "技术" };
    public string[] KindOptions { get; } = { "月考", "期中", "期末", "模拟", "联考", "其他" };

    private void NewExam()
    {
        var exam = new Exam { Kind = "月考" };
        EditingExam = exam;
        _isNewExam = true;
        _editingIndex = -1;
        IsPanelOpen = true;
        OnPropertyChanged(nameof(PanelTitle));
        AddSubject();
        AddSubject();
    }

    private void StartEdit(Exam exam)
    {
        var clone = exam.Clone();
        EditingExam = clone;
        _isNewExam = false;
        _editingIndex = Exams.IndexOf(exam);
        IsPanelOpen = true;
        OnPropertyChanged(nameof(PanelTitle));
    }

    public void AddSubjectInternal() => AddSubject();

    private void AddSubject()
    {
        if (EditingExam is null || EditingExam.IsFull) return;
        EditingExam.Subjects.Add(new SubjectEntry());
        EditingExam.RefreshAll();
        OnPropertyChanged(nameof(SubjectHint));
        OnPropertyChanged(nameof(SubjectLimitReached));
        AddSubjectCommand.RaiseCanExecuteChanged();
    }

    public void SetExamKind(string kind)
    {
        if (EditingExam is null) return;
        EditingExam.Kind = kind;
        OnPropertyChanged(nameof(EditingExam));
    }

    public void RemoveSubject(SubjectEntry subject)
    {
        if (EditingExam is null) return;
        EditingExam.Subjects.Remove(subject);
        EditingExam.RefreshAll();
        OnPropertyChanged(nameof(SubjectHint));
        OnPropertyChanged(nameof(SubjectLimitReached));
        AddSubjectCommand.RaiseCanExecuteChanged();
    }

    private void SaveEdit()
    {
        if (EditingExam is null) return;

        var exam = EditingExam;
        // 丢弃完全空白的科目行
        var blanks = exam.Subjects.Where(s => string.IsNullOrWhiteSpace(s.Subject) && s.Score is null && s.FullScore is null
                                              && s.ClassRank is null && s.GradeRank is null && s.RatedScore is null).ToList();
        foreach (var b in blanks) exam.Subjects.Remove(b);

        if (exam.Subjects.Count > Exam.MaxSubjects)
        {
            ShowToast($"一次考试最多 {Exam.MaxSubjects} 门科目", true);
            return;
        }

        PushUndo();
        exam.RefreshAll();

        if (_isNewExam || _editingIndex < 0 || _editingIndex >= Exams.Count)
            Exams.Add(exam);
        else
            Exams[_editingIndex] = exam;

        ClosePanel();
        MarkDirty("已保存");
        RebuildList();
        RefreshDerived();
    }

    private void ClosePanel()
    {
        IsPanelOpen = false;
        EditingExam = null;
        _editingIndex = -1;
        _isNewExam = false;
    }

    private void DeleteExam(Exam exam)
    {
        var result = MessageBox.Show($"确定删除「{exam.DisplayName}」及其 {exam.SubjectCount} 门科目吗？\n删除后可用 Ctrl+Z 撤销。",
            "删除考试", MessageBoxButton.OKCancel, MessageBoxImage.Warning);
        if (result != MessageBoxResult.OK) return;

        PushUndo();
        Exams.Remove(exam);
        MarkDirty("已删除");
        RebuildList();
        RefreshDerived();
        ShowToast("已删除，可按 Ctrl+Z 撤销");
    }

    private void PushUndo()
    {
        try
        {
            var snapshot = JsonSerializer.Serialize(ToData(), BookStore.JsonOptions);
            _undo.Push(snapshot);
            while (_undo.Count > 50) _undo.TrimBottom();
            OnPropertyChanged(nameof(UndoText));
            UndoCommand.RaiseCanExecuteChanged();
        }
        catch { /* 快照失败不阻断主流程 */ }
    }

    private void Undo()
    {
        if (_undo.Count == 0) return;
        try
        {
            var json = _undo.Pop();
            var data = JsonSerializer.Deserialize<ScoreBookData>(json, BookStore.JsonOptions);
            if (data is null) return;
            ApplyData(data);
            MarkDirty("已撤销");
            ShowToast("已撤销上一步操作");
        }
        catch { ShowToast("撤销失败", true); }
        finally
        {
            OnPropertyChanged(nameof(UndoText));
            UndoCommand.RaiseCanExecuteChanged();
        }
    }

    // ---------------- 数据读写 ----------------

    private void LoadFromDisk(string path)
    {
        var result = BookStore.Load(path);
        if (!string.IsNullOrEmpty(result.Error) && !result.RecoveredFromBackup)
            ShowToast(result.Error, true);

        ApplyData(result.Data);
        FilePath = path;
        RememberFile(path);

        SaveState = result.FileExisted ? "已载入" : "新建数据文件";
        if (result.RecoveredFromBackup)
        {
            SaveState = "已从备份恢复";
            ShowToast("原文件损坏，已从备份恢复：" + System.IO.Path.GetFileName(result.BackupPath), true);
        }
    }

    private void ApplyData(ScoreBookData data)
    {
        _data = data;
        Exams.Clear();
        foreach (var e in data.Exams) { e.RefreshAll(); Exams.Add(e); }
        RebuildList();
        RefreshDerived();
        RaiseStats();
    }

    private ScoreBookData ToData()
    {
        var data = new ScoreBookData
        {
            SchemaVersion = 1,
            App = "ScoreBook/1.0",
            CreatedAt = _data.CreatedAt,
            UpdatedAt = DateTimeOffset.Now,
            Exams = new ObservableCollection<Exam>(Exams)
        };
        return data;
    }

    private void MarkDirty(string state)
    {
        _isDirty = true;
        SaveState = state + " · 待保存";
        _autosave.Stop();
        _autosave.Start();
    }

    private void SaveNow()
    {
        if (!_isDirty) { SaveState = "已保存 " + DateTime.Now.ToString("HH:mm:ss"); return; }
        try
        {
            var dir = System.IO.Path.GetDirectoryName(FilePath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

            BookStore.Save(FilePath, ToData(), BackupEnabled);
            _isDirty = false;
            SaveState = "已保存 " + DateTime.Now.ToString("HH:mm:ss");
            OnPropertyChanged(nameof(DataSizeText));
            App.Settings.LastFilePath = FilePath;
            AppSettingsService.Save(App.Settings);
        }
        catch (Exception ex)
        {
            SaveState = "保存失败";
            ShowToast("保存失败：" + ex.Message, true);
        }
    }

    private void RememberFile(string path)
    {
        App.Settings.LastFilePath = path;
        App.Settings.RecentFiles.RemoveAll(p => string.Equals(p, path, StringComparison.OrdinalIgnoreCase));
        App.Settings.RecentFiles.Insert(0, path);
        while (App.Settings.RecentFiles.Count > 8) App.Settings.RecentFiles.RemoveAt(App.Settings.RecentFiles.Count - 1);
        AppSettingsService.Save(App.Settings);

        RecentFiles.Clear();
        foreach (var p in App.Settings.RecentFiles) RecentFiles.Add(p);
        OnPropertyChanged(nameof(FileFolder));
        OnPropertyChanged(nameof(FileName));
        OnPropertyChanged(nameof(DataSizeText));
    }

    private void OpenPath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return;
        if (Equals(path, FilePath)) return;
        var result = BookStore.Load(path);
        if (!result.FileExisted && !string.IsNullOrEmpty(result.Error))
        {
            ShowToast("无法打开：" + result.Error, true);
            return;
        }
        ApplyData(result.Data);
        FilePath = path;
        _isDirty = false;
        SaveState = "已载入 " + System.IO.Path.GetFileName(path);
        RememberFile(path);
        _undo.Clear();
        UndoCommand.RaiseCanExecuteChanged();
        OnPropertyChanged(nameof(UndoText));
        ShowToast("已打开 " + System.IO.Path.GetFileName(path));
    }

    private void ChangeLocation()
    {
        var dialog = new SaveFileDialog
        {
            Title = "选择数据文件位置",
            Filter = "成绩册数据 (*.json)|*.json|所有文件 (*.*)|*.*",
            FileName = System.IO.Path.GetFileName(FilePath),
            InitialDirectory = System.IO.Path.GetDirectoryName(FilePath),
            OverwritePrompt = false
        };
        if (dialog.ShowDialog() != true) return;

        var target = dialog.FileName;
        if (!string.Equals(target, FilePath, StringComparison.OrdinalIgnoreCase))
        {
            if (File.Exists(target))
            {
                var r = MessageBox.Show("该位置已有数据文件，是否载入它？\n选择「否」将把当前数据保存到该位置。", "文件已存在",
                    MessageBoxButton.YesNoCancel, MessageBoxImage.Question);
                if (r == MessageBoxResult.Cancel) return;
                if (r == MessageBoxResult.Yes)
                {
                    OpenPath(target);
                    return;
                }
            }

            FilePath = target;
            RememberFile(target);
            _isDirty = true;
            SaveNow();
            ShowToast("数据位置已更新");
        }
    }

    private void OpenFile()
    {
        var dialog = new OpenFileDialog
        {
            Title = "打开成绩册数据",
            Filter = "成绩册数据 (*.json)|*.json|所有文件 (*.*)|*.*",
            InitialDirectory = System.IO.Path.GetDirectoryName(FilePath)
        };
        if (dialog.ShowDialog() == true) OpenPath(dialog.FileName);
    }

    private void NewFile()
    {
        var dialog = new SaveFileDialog
        {
            Title = "新建数据文件",
            Filter = "成绩册数据 (*.json)|*.json",
            FileName = "scorebook.json",
            InitialDirectory = Paths.DocumentsRoot()
        };
        if (dialog.ShowDialog() != true) return;

        if (File.Exists(dialog.FileName))
        {
            ShowToast("目标文件已存在，请换一个位置", true);
            return;
        }

        ApplyData(new ScoreBookData());
        FilePath = dialog.FileName;
        _undo.Clear();
        UndoCommand.RaiseCanExecuteChanged();
        OnPropertyChanged(nameof(UndoText));
        MarkDirty("已新建");
        RememberFile(dialog.FileName);
        ShowToast("已新建空白数据文件");
    }

    private void OpenFolder()
    {
        try
        {
            var dir = System.IO.Path.GetDirectoryName(FilePath);
            if (string.IsNullOrEmpty(dir)) return;
            Directory.CreateDirectory(dir);
            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{dir}\"") { UseShellExecute = true });
        }
        catch (Exception ex) { ShowToast("打开文件夹失败：" + ex.Message, true); }
    }

    private void ExportJson()
    {
        var dialog = new SaveFileDialog
        {
            Title = "导出为 JSON",
            Filter = "JSON (*.json)|*.json",
            FileName = "成绩册导出_" + DateTime.Now.ToString("yyyyMMdd") + ".json"
        };
        if (dialog.ShowDialog() != true) return;
        try
        {
            BookStore.Save(dialog.FileName, ToData(), rotateBackup: false);
            ShowToast("已导出 JSON");
        }
        catch (Exception ex) { ShowToast("导出失败：" + ex.Message, true); }
    }

    private void ExportCsv()
    {
        var dialog = new SaveFileDialog
        {
            Title = "导出为 CSV",
            Filter = "CSV (*.csv)|*.csv",
            FileName = "成绩册导出_" + DateTime.Now.ToString("yyyyMMdd") + ".csv"
        };
        if (dialog.ShowDialog() != true) return;
        try
        {
            Csv.ExportToFile(dialog.FileName, ToData());
            ShowToast("已导出 CSV，可用 Excel 打开");
        }
        catch (Exception ex) { ShowToast("导出失败：" + ex.Message, true); }
    }

    private void ImportCsv()
    {
        var dialog = new OpenFileDialog { Title = "导入 CSV", Filter = "CSV (*.csv)|*.csv|所有文件 (*.*)|*.*" };
        if (dialog.ShowDialog() != true) return;

        try
        {
            var text = File.ReadAllText(dialog.FileName);
            var result = Csv.Import(text);
            if (result.Exams.Count == 0)
            {
                ShowToast(result.Errors.FirstOrDefault() ?? "没有可导入的数据", true);
                return;
            }

            var message = $"解析到 {result.Exams.Count} 场考试、{result.Exams.Sum(e => e.Subjects.Count)} 门科目。\n\n" +
                          "「是」= 追加到现有数据\n「否」= 覆盖同名同日期考试\n「取消」= 放弃导入";
            var choice = MessageBox.Show(message, "导入 CSV", MessageBoxButton.YesNoCancel, MessageBoxImage.Question);
            if (choice == MessageBoxResult.Cancel) return;

            PushUndo();

            if (choice == MessageBoxResult.No)
            {
                foreach (var exam in result.Exams)
                {
                    var existing = Exams.FirstOrDefault(e =>
                        string.Equals(e.Name, exam.Name, StringComparison.Ordinal) &&
                        e.Date?.Date == exam.Date?.Date);
                    if (existing is not null) Exams.Remove(existing);
                    Exams.Add(exam);
                }
            }
            else
            {
                foreach (var exam in result.Exams) Exams.Add(exam);
            }

            MarkDirty("已导入");
            RebuildList();
            RefreshDerived();
            RaiseStats();

            if (result.Errors.Count > 0)
                ShowToast($"导入完成，{result.Errors.Count} 行被跳过", true);
            else
                ShowToast("导入完成");
        }
        catch (Exception ex) { ShowToast("导入失败：" + ex.Message, true); }
    }

    // ---------------- 更新 ----------------

    private bool _isCheckingUpdate;
    private string _updateStatus = "";
    private bool _updateAvailable;
    private string _releaseUrl = "";
    private string _downloadUrl = "";

    public string AppVersion => UpdateService.CurrentVersion;
    public string AppVersionText => "版本 " + AppVersion;

    public bool IsCheckingUpdate
    {
        get => _isCheckingUpdate;
        private set { if (Set(ref _isCheckingUpdate, value)) { OnPropertyChanged(nameof(CheckUpdateText)); CheckUpdateCommand?.RaiseCanExecuteChanged(); } }
    }

    public string CheckUpdateText => IsCheckingUpdate ? "正在检查…" : "检查更新";

    public string UpdateStatus { get => _updateStatus; private set => Set(ref _updateStatus, value); }
    public bool UpdateAvailable { get => _updateAvailable; private set => Set(ref _updateAvailable, value); }
    public bool HasUpdateStatus => !string.IsNullOrWhiteSpace(UpdateStatus);

    private async void CheckUpdate()
    {
        if (IsCheckingUpdate) return;
        IsCheckingUpdate = true;
        UpdateAvailable = false;
        UpdateStatus = "正在检查更新…";
        OnPropertyChanged(nameof(HasUpdateStatus));

        try
        {
            var info = await UpdateService.CheckAsync();
            _releaseUrl = info.ReleaseUrl;
            _downloadUrl = info.DownloadUrl;

            if (!string.IsNullOrEmpty(info.Error))
            {
                UpdateStatus = "检查失败：" + info.Error;
            }
            else if (info.HasUpdate)
            {
                UpdateAvailable = true;
                UpdateStatus = string.IsNullOrEmpty(info.LatestVersion)
                    ? "发现新版本"
                    : $"发现新版本 {info.LatestVersion}（当前 {info.CurrentVersion}）";
                ShowToast("有可用的新版本 " + info.LatestVersion);
            }
            else
            {
                UpdateStatus = $"已是最新版本（{info.CurrentVersion}）";
                ShowToast("已是最新版本");
            }
        }
        catch (Exception ex)
        {
            UpdateStatus = "检查失败：" + ex.Message;
        }
        finally
        {
            IsCheckingUpdate = false;
            OnPropertyChanged(nameof(HasUpdateStatus));
        }
    }

    // ---------------- 主题 ----------------

    private void ApplyTheme(string mode)
    {
        ThemeMode = mode;
        App.Settings.Theme = mode;
        AppSettingsService.Save(App.Settings);
        ThemeService.Apply(mode);
        RefreshDerived();
    }

    // ---------------- 派生展示 ----------------

    public void RebuildList()
    {
        var keyword = SearchText?.Trim() ?? "";
        IEnumerable<Exam> query = Exams;

        if (keyword.Length > 0)
        {
            query = query.Where(e =>
                e.DisplayName.Contains(keyword, StringComparison.OrdinalIgnoreCase) ||
                (e.Kind ?? "").Contains(keyword, StringComparison.OrdinalIgnoreCase) ||
                e.Subjects.Any(s => s.DisplaySubject.Contains(keyword, StringComparison.OrdinalIgnoreCase)));
        }

        query = SortKey switch
        {
            "rate" => query.OrderByDescending(e => e.OverallRate ?? -1),
            "name" => query.OrderBy(e => e.DisplayName, StringComparer.CurrentCulture),
            _ => query.OrderByDescending(e => e.Date ?? DateTime.MinValue)
        };

        FilteredExams.Clear();
        foreach (var e in query) FilteredExams.Add(e);

        RecentExams.Clear();
        foreach (var e in OrderedByDate().Reverse().Take(3)) RecentExams.Add(e);

        OnPropertyChanged(nameof(HasExams));
        OnPropertyChanged(nameof(HasNoExams));
        OnPropertyChanged(nameof(FilteredEmpty));
        OnPropertyChanged(nameof(LatestExamName));
        OnPropertyChanged(nameof(LatestRateText));
        OnPropertyChanged(nameof(AverageRateText));
    }

    public bool FilteredEmpty => HasExams && FilteredExams.Count == 0;

    private IEnumerable<Exam> OrderedByDate()
        => Exams.OrderBy(e => e.Date ?? DateTime.MinValue).ThenBy(e => e.Name);

    public void RaiseStats()
    {
        OnPropertyChanged(nameof(ExamCount));
        OnPropertyChanged(nameof(SubjectCount));
        OnPropertyChanged(nameof(ExamCountText));
        OnPropertyChanged(nameof(SubjectCountText));
        OnPropertyChanged(nameof(HasExams));
        OnPropertyChanged(nameof(HasNoExams));
    }

    public void RefreshDerived()
    {
        BuildRateSeries();
        BuildRankSeries();
        BuildSubjectBars();
        OnPropertyChanged(nameof(LatestRateText));
        OnPropertyChanged(nameof(AverageRateText));
        OnPropertyChanged(nameof(AverageRankText));
        OnPropertyChanged(nameof(LatestExamName));
        OnPropertyChanged(nameof(HasTrendData));
        OnPropertyChanged(nameof(TrendEmptyHint));
        RaiseStats();
    }

    public bool HasTrendData => Exams.Count > 0;

    public string TrendEmptyHint => Exams.Count == 0
        ? "还没有考试记录，先去「成绩记录」添加一场考试吧"
        : "现有记录缺少得分或总分，填写后这里会自动生成曲线";

    private void BuildRateSeries()
    {
        RateSeries.Clear();
        var points = new List<ChartPoint>();

        foreach (var exam in OrderedByDate())
        {
            double? value = null;
            if (RateMode == "rated")
            {
                var rated = exam.Subjects.Where(s => s.RatedRate.HasValue).Select(s => s.RatedRate!.Value).ToList();
                if (rated.Count > 0) value = (double)Math.Round(rated.Average(), 1);
            }
            else if (exam.OverallRate.HasValue)
            {
                value = (double)exam.OverallRate.Value;
            }

            var label = exam.Date.HasValue ? exam.Date.Value.ToString("MM-dd") : exam.DisplayName;
            if (label.Length > 6) label = label.Substring(0, 6);
            points.Add(new ChartPoint(label, value));
        }

        RateSeries.Add(new ChartSeries("得分率", Brush("Primary"), points));
    }

    private void BuildRankSeries()
    {
        RankSeries.Clear();
        var classPoints = new List<ChartPoint>();
        var gradePoints = new List<ChartPoint>();

        foreach (var exam in OrderedByDate())
        {
            var label = exam.Date.HasValue ? exam.Date.Value.ToString("MM-dd") : exam.DisplayName;
            if (label.Length > 6) label = label.Substring(0, 6);

            var c = exam.Subjects.Where(s => s.ClassRank.HasValue && s.ClassSize is > 0)
                .Select(s => (double)s.ClassRank!.Value / s.ClassSize!.Value * 100).ToList();
            var g = exam.Subjects.Where(s => s.GradeRank.HasValue && s.GradeSize is > 0)
                .Select(s => (double)s.GradeRank!.Value / s.GradeSize!.Value * 100).ToList();

            classPoints.Add(new ChartPoint(label, c.Count == 0 ? null : Math.Round(c.Average(), 1)));
            gradePoints.Add(new ChartPoint(label, g.Count == 0 ? null : Math.Round(g.Average(), 1)));
        }

        RankSeries.Add(new ChartSeries("班级排名", Brush("Primary"), classPoints));
        RankSeries.Add(new ChartSeries("年级排名", Brush("Warning"), gradePoints));
    }

    private void BuildSubjectBars()
    {
        SubjectBars.Clear();
        var latest = OrderedByDate().LastOrDefault();
        if (latest is null) return;

        foreach (var s in latest.Subjects)
        {
            double? value = RateMode == "rated"
                ? (double?)s.RatedRate
                : (double?)s.ScoreRate;
            SubjectBars.Add(new BarItem(string.IsNullOrWhiteSpace(s.Subject) ? "—" : s.Subject, value));
        }

        OnPropertyChanged(nameof(SubjectBarTitle));
    }

    public string SubjectBarTitle => OrderedByDate().LastOrDefault() is { } e
        ? e.DisplayName + " · 各科得分率"
        : "各科得分率";

    private static Brush Brush(string key)
    {
        var res = Application.Current?.TryFindResource(key) as SolidColorBrush;
        return res ?? new SolidColorBrush(Colors.Gray);
    }

    // ---------------- Toast ----------------

    public void ShowToast(string message, bool isError = false)
    {
        ToastText = message;
        ToastIsError = isError;
        ToastVisible = true;
        _toastTimer.Stop();
        _toastTimer.Start();
    }

    public void SaveBeforeExit() => SaveNow();

    // ---------------- 自检入口（仅 --selftest 使用） ----------------

    public ScoreBookData ToDataForTest() => ToData();

    public void ChangeLocationTo(string path)
    {
        FilePath = path;
        RememberFile(path);
        _isDirty = true;
    }

    public void SaveNowForce()
    {
        _isDirty = true;
        SaveNow();
    }

    public void DeleteExamForTest(Exam exam)
    {
        PushUndo();
        Exams.Remove(exam);
        MarkDirty("已删除");
        RebuildList();
        RefreshDerived();
    }

    public void ReloadFrom(string path) => OpenPath(path);

    private static string SizeText(long bytes) => bytes switch
    {
        < 1024 => bytes + " B",
        < 1024 * 1024 => (bytes / 1024.0).ToString("0.0") + " KB",
        _ => (bytes / 1024.0 / 1024.0).ToString("0.0") + " MB"
    };
}

internal static class StackExtensions
{
    public static void TrimBottom<T>(this Stack<T> stack)
    {
        var items = stack.Reverse().Skip(1).Reverse().ToList();
        stack.Clear();
        foreach (var item in items) stack.Push(item);
    }
}