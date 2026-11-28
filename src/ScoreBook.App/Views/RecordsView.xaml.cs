using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using ScoreBook.Core;

namespace ScoreBook.App.Views;

public partial class RecordsView : UserControl
{
    public RecordsView() => InitializeComponent();

    public void FocusSearch()
    {
        SearchBox.Focus();
        SearchBox.SelectAll();
    }

    private void ExamHeader_MouseDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (sender is FrameworkElement fe && fe.DataContext is Exam exam && e.OriginalSource is not System.Windows.Controls.Button)
        {
            exam.IsExpanded = !exam.IsExpanded;
            e.Handled = true;
        }
    }

    private void SearchBox_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key != System.Windows.Input.Key.Escape) return;
        SearchBox.Clear();
        e.Handled = true;
    }

    private void ToggleExam_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement fe || fe.DataContext is not Exam exam) return;
        exam.IsExpanded = !exam.IsExpanded;

        if (fe.RenderTransform is RotateTransform rot)
            rot.Angle = exam.IsExpanded ? 90 : 0;

        if (fe.ToolTip is string) fe.ToolTip = exam.IsExpanded ? "收起科目明细" : "展开科目明细";
    }
}