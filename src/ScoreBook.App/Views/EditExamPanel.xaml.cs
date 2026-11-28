using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using ScoreBook.Core;

namespace ScoreBook.App.Views;

public partial class EditExamPanel : UserControl
{
    public EditExamPanel() => InitializeComponent();

    private static readonly HashSet<string> NumberPaths = new()
    {
        "Score", "FullScore", "RatedScore", "RatedFullScore",
        "ClassAverage", "GradeAverage"
    };

    private static readonly HashSet<string> IntegerPaths = new()
    {
        "ClassRank", "ClassSize", "GradeRank", "GradeSize", "RatedClassRank", "RatedGradeRank"
    };

    /// <summary>成绩类字段只接受数字：整数栏不允许小数点，得分类允许一个小数点。</summary>
    private void Root_PreviewTextInput(object sender, System.Windows.Input.TextCompositionEventArgs e)
    {
        if (sender is not TextBox box) return;
        var path = box.GetBindingExpression(TextBox.TextProperty)?.ParentBinding.Path?.Path;
        if (path is null) return;

        var isNumber = NumberPaths.Contains(path);
        var isInteger = IntegerPaths.Contains(path);
        if (!isNumber && !isInteger) return;

        foreach (var ch in e.Text)
        {
            if (char.IsControl(ch)) continue;
            if (isInteger && !char.IsDigit(ch)) { e.Handled = true; return; }
            if (isNumber && !(char.IsDigit(ch) || ch == '.' || ch == '-')) { e.Handled = true; return; }
            if (isNumber && ch == '.' && box.Text.Contains('.')) { e.Handled = true; return; }
        }
    }

    private static SubjectEntry? SubjectOf(object sender)
        => (sender as FrameworkElement)?.DataContext as SubjectEntry;

    private void KindChip_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement fe && fe.DataContext is string kind && DataContext is ViewModels.MainViewModel vm)
            vm.SetExamKind(kind);
    }

    private void PresetChip_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement fe && fe.DataContext is string preset && SubjectOf(fe) is { } subject)
        {
            subject.Subject = preset;
            if (fe.Parent is Panel panel) panel.Children.OfType<ToggleButton>().ToList().ForEach(t => { });
        }
    }

    private void RemoveSubject_Click(object sender, RoutedEventArgs e)
    {
        if (SubjectOf(sender) is not { } subject) return;
        if (DataContext is ViewModels.MainViewModel vm)
            vm.RemoveSubjectCommand.Execute(subject);
    }

    private void RatedUnset_Click(object sender, RoutedEventArgs e)
    {
        if (SubjectOf(sender) is { } s) s.IsRated = null;
    }

    private void RatedFalse_Click(object sender, RoutedEventArgs e)
    {
        if (SubjectOf(sender) is { } s) s.IsRated = false;
    }

    private void RatedTrue_Click(object sender, RoutedEventArgs e)
    {
        if (SubjectOf(sender) is { } s) s.IsRated = true;
    }
}