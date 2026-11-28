using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ScoreBook.App.ViewModels;
using ScoreBook.Core;

namespace ScoreBook.App;

/// <summary>诊断用：--selftest 逐条写日志（便于定位卡住的位置），并离屏渲染页面。</summary>
public static class SelfTest
{
    private static string _logPath = "";
    private static int _failures;

    private static void Write(string line)
    {
        try { File.AppendAllText(_logPath, line + Environment.NewLine, new UTF8Encoding(false)); } catch { }
    }

    private static void Check(string name, Func<bool> body)
    {
        try
        {
            var ok = body();
            Write((ok ? "PASS  " : "FAIL  ") + name);
            if (!ok) _failures++;
        }
        catch (Exception ex)
        {
            Write("ERROR " + name + " :: " + ex.GetType().Name + ": " + ex.Message);
            _failures++;
        }
    }

    public static int Run(string dataPath, string outputDir)
    {
        _logPath = Path.Combine(outputDir, "selftest.log");
        try { File.WriteAllText(_logPath, "", new UTF8Encoding(false)); } catch { }
        Write("=== ScoreBook self test ===");

        try
        {
            ScoreBookData? data = null;
            Check("Load sample file", () =>
            {
                var result = BookStore.Load(dataPath);
                data = result.Data;
                return result.FileExisted && data.Exams.Count >= 2 && data.Exams[1].Subjects.Count == 7;
            });

            Check("Rate 132/150 = 88.0", () => Metrics.Rate(132, 150) == 88.0m);
            Check("Null is not zero", () => Metrics.Rate(null, 150) is null && Metrics.Rate(0, 150) == 0m);
            Check("Percentile 4/46 = 8.7", () =>
            {
                var p = Metrics.Percentile(4, 46);
                return p.HasValue && Math.Abs(p.Value - 8.7) < 0.05;
            });
            Check("CSV roundtrip on sample", () =>
            {
                var text = Csv.Export(BookStore.Load(dataPath).Data);
                var back = Csv.Import(text);
                return back.Exams.Count == 2 && back.Errors.Count == 0;
            });

            Write("--- creating view model ---");
            var vm = new MainViewModel();
            App.Settings.LastFilePath = dataPath;
            vm.ReloadFrom(dataPath);
            Check("VM loaded exams", () => vm.Exams.Count == 2 && vm.Exams.Sum(e => e.Subjects.Count) == 12);
            Check("Dashboard stats", () => vm.ExamCountText == "2" && vm.SubjectCountText == "12" && vm.LatestRateText != "—");

            Write("--- creating window ---");
            var win = new MainWindow { DataContext = vm };
            var root = (FrameworkElement)win.Content;
            root.Width = 1320;
            root.Height = 820;
            Write("--- window content ready ---");

            void LayoutAndRender(FrameworkElement el, string file, string dir)
            {
                root.Measure(new Size(1320, 820));
                root.Arrange(new Rect(0, 0, 1320, 820));
                root.UpdateLayout();
                var rtb = new RenderTargetBitmap(1320, 820, 96, 96, PixelFormats.Pbgra32);
                rtb.Render(root);
                var encoder = new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(rtb));
                using var fs = File.Create(Path.Combine(dir, file));
                encoder.Save(fs);
            }

            void Render(string file)
            {
                root.Measure(new Size(1320, 820));
                root.Arrange(new Rect(0, 0, 1320, 820));
                root.UpdateLayout();
                var rtb = new RenderTargetBitmap(1320, 820, 96, 96, PixelFormats.Pbgra32);
                rtb.Render(root);
                var encoder = new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(rtb));
                using var fs = File.Create(Path.Combine(outputDir, file));
                encoder.Save(fs);
            }

            var audit = new StringBuilder();
            foreach (var page in new[] { "dashboard", "records", "trends", "settings" })
            {
                var captured = page;
                Check("Render page " + captured, () =>
                {
                    vm.SetPageCommand.Execute(captured);
                    Render("page-" + captured + ".png");
                    LayoutAudit.Write(root, outputDir, captured, audit);
                    return true;
                });
            }

            Check("Render edit panel", () =>
            {
                vm.SetPageCommand.Execute("records");
                vm.NewExamCommand.Execute(null);
                Render("page-editpanel.png");
                LayoutAudit.Write(root, outputDir, "edit-panel", audit);
                var ok = vm.IsPanelOpen && vm.EditingExam is not null;
                vm.CancelEditCommand.Execute(null);
                return ok;
            });

            Check("Records page shows exam cards", () =>
            {
                vm.SetPageCommand.Execute("records");
                LayoutAndRender(root, "page-records.png", outputDir);
                var examTexts = LayoutAudit.FindAll<TextBlock>(root)
                    .Count(tb => tb.DataContext is Exam && tb.Text == vm.Exams[0].DisplayName);
                var subjectRows = LayoutAudit.FindAll<TextBlock>(root).Count(tb => tb.DataContext is SubjectEntry);
                return examTexts >= 1 && subjectRows >= 10;
            });

            Check("Charts actually draw ink", () =>
            {
                vm.SetPageCommand.Execute("trends");
                LayoutAndRender(root, "page-trends.png", outputDir);
                var charts = LayoutAudit.FindAll<FrameworkElement>(root)
                    .Where(f => f is ScoreBook.App.Controls.TrendChart or ScoreBook.App.Controls.BarChart).ToList();
                if (charts.Count < 3) return false;
                return charts.All(c => LayoutAudit.InkRatio(c) > 1.0);
            });

            Check("Hero typography and sidebar nav present", () =>
            {
                var all = LayoutAudit.FindAll<TextBlock>(root).ToList();
                var hero = all.Any(tb => tb.FontSize >= 40);
                var nav = all.Count(tb => tb.Text is "总览" or "成绩记录" or "趋势分析" or "设置") >= 4;
                return hero && nav;
            });

            // 浅色主题再渲染一遍，确认主题切换真的换色
            Check("Render pages in light theme", () =>
            {
                vm.SetThemeCommand.Execute("light");
                foreach (var page in new[] { "dashboard", "records", "trends", "settings" })
                {
                    vm.SetPageCommand.Execute(page);
                    Render("light-" + page + ".png");
                }
                var lightColors = LayoutAudit.SampleColors(root);
                vm.SetThemeCommand.Execute("dark");
                vm.SetPageCommand.Execute("dashboard");
                Render("page-dashboard.png");
                var darkColors = LayoutAudit.SampleColors(root);
                audit.AppendLine("主题对比 → 浅色: " + lightColors);
                audit.AppendLine("主题对比 → 深色: " + darkColors);
                return lightColors != darkColors;
            });

            try { File.WriteAllText(Path.Combine(outputDir, "audit.log"), audit.ToString(), new UTF8Encoding(false)); }
            catch { }

            Check("Pages render distinct content", () =>
            {
                var sizes = new[] { "dashboard", "records", "trends", "settings" }
                    .Select(pg => new FileInfo(Path.Combine(outputDir, "page-" + pg + ".png")).Length).ToList();
                return sizes.Distinct().Count() >= 3;
            });

            Check("Subject limit is 9", () =>
            {
                vm.NewExamCommand.Execute(null);
                for (var i = 0; i < 20; i++) vm.AddSubjectInternal();
                var count = vm.EditingExam!.Subjects.Count;
                vm.CancelEditCommand.Execute(null);
                return count == Exam.MaxSubjects;
            });

            Check("Save + reload roundtrip", () =>
            {
                var target = Path.Combine(outputDir, "selftest-data.json");
                if (File.Exists(target)) File.Delete(target);
                vm.ChangeLocationTo(target);
                vm.NewExamCommand.Execute(null);
                vm.EditingExam!.Name = "自检考试";
                vm.EditingExam.Date = new DateTime(2026, 11, 28);
                var s = vm.EditingExam.Subjects[0];
                s.Subject = "物理"; s.Score = 88; s.FullScore = 100;
                s.ClassRank = 3; s.ClassSize = 45; s.GradeRank = 20; s.GradeSize = 700;
                s.IsRated = true; s.RatedScore = 91;
                vm.SaveEditCommand.Execute(null);
                vm.SaveNowForce();

                var reloaded = BookStore.Load(target);
                var exam = reloaded.Data.Exams.FirstOrDefault(e => e.DisplayName == "自检考试");
                return exam is not null && exam.Subjects.Count >= 1 && exam.Subjects[0].ScoreRate == 88.0m
                       && exam.Subjects[0].IsRated == true && exam.Subjects[0].RatedScore == 91;
            });

            Check("Backup rotation creates .bak.1", () =>
            {
                var target = Path.Combine(outputDir, "selftest-data.json");
                vm.ChangeLocationTo(target);
                vm.SaveNowForce();
                vm.SaveNowForce();
                return File.Exists(BookStore.BackupPath(target, 1));
            });

            Check("Undo restores deleted exam", () =>
            {
                var before = vm.Exams.Count;
                if (before == 0) return false;
                vm.DeleteExamForTest(vm.Exams[0]);
                var afterDelete = vm.Exams.Count;
                vm.UndoCommand.Execute(null);
                return afterDelete == before - 1 && vm.Exams.Count == before;
            });
        }
        catch (Exception ex)
        {
            Write("FATAL " + ex);
            _failures++;
        }

        Write(_failures == 0 ? "ALL PASS" : _failures + " FAILURE(S)");
        return _failures == 0 ? 0 : 1;
    }
}