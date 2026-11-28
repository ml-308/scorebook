using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using ScoreBook.App.Infra;
using ScoreBook.Core;

namespace ScoreBook.App.Views;

public partial class EditExamPanel : UserControl
{
    public EditExamPanel()
    {
        InitializeComponent();
        AddHandler(DataObject.PastingEvent, new DataObjectPastingEventHandler(OnPaste));
        AddHandler(TextBox.LostFocusEvent, new RoutedEventHandler(OnBoxLostFocus), true);
    }

    // ---------------- 取值辅助 ----------------

    private static SubjectEntry? SubjectOf(DependencyObject? node)
    {
        while (node is not null)
        {
            if (node is FrameworkElement fe && fe.DataContext is SubjectEntry subject) return subject;
            node = VisualTreeHelper.GetParent(node);
        }
        return null;
    }

    private static string? BindingPath(TextBox box)
        => box.GetBindingExpression(TextBox.TextProperty)?.ParentBinding.Path?.Path;

    private static TextBox? BoxOf(object sender) => sender as TextBox;

    // ---------------- 科目预设 ----------------

    private void PresetChip_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement fe || SubjectOf(fe) is not { } subject) return;

        var preset = fe.DataContext as string;
        if (string.IsNullOrEmpty(preset))
        {
            // 兜底：从按钮内容取
            preset = (fe as Button)?.Content?.ToString();
        }
        if (string.IsNullOrEmpty(preset)) return;

        subject.Subject = preset;

        // 同一张卡片里的其它预设按钮恢复常态，当前这个加粗提示「已选」
        if (VisualTreeHelper.GetParent(fe) is Panel panel)
        {
            foreach (var child in panel.Children.OfType<ContentPresenter>())
            {
                if (child.Content is not Button other) continue;
                other.FontWeight = other == fe ? FontWeights.Bold : FontWeights.Normal;
            }
        }
        e.Handled = true;
    }

    private void KindChip_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement fe && fe.DataContext is string kind && DataContext is ViewModels.MainViewModel vm)
            vm.SetExamKind(kind);
    }

    private void RemoveSubject_Click(object sender, RoutedEventArgs e)
    {
        if (SubjectOf(sender as DependencyObject) is not { } subject) return;
        if (DataContext is ViewModels.MainViewModel vm) vm.RemoveSubjectCommand.Execute(subject);
    }

    private void RatedUnset_Click(object sender, RoutedEventArgs e)
    {
        if (SubjectOf(sender as DependencyObject) is { } s) s.IsRated = null;
    }

    private void RatedFalse_Click(object sender, RoutedEventArgs e)
    {
        if (SubjectOf(sender as DependencyObject) is { } s) s.IsRated = false;
    }

    private void RatedTrue_Click(object sender, RoutedEventArgs e)
    {
        if (SubjectOf(sender as DependencyObject) is { } s) s.IsRated = true;
    }

    // ---------------- 输入格式 ----------------

    private void Root_PreviewTextInput(object sender, TextCompositionEventArgs e)
    {
        var box = BoxOf(e.Source);
        if (box is null) return;

        var path = BindingPath(box);
        if (!InputFormat.IsNumberField(path)) return;

        var input = InputFormat.Normalize(e.Text);
        if (input.Length == 0)
        {
            e.Handled = true;
            return;
        }

        var integer = InputFormat.IsIntegerField(path);
        var proposed = ComposeText(box, input);
        if (!InputFormat.IsValidNumber(proposed, integer))
        {
            e.Handled = true;
            return;
        }

        // 输入的是全角数字：拦下原始字符，自己把半角塞进去
        if (!string.Equals(input, e.Text, StringComparison.Ordinal))
        {
            e.Handled = true;
            InsertAtCaret(box, input);
        }
    }

    private void OnPaste(object sender, DataObjectPastingEventArgs e)
    {
        if (e.Source is not TextBox box) return;
        var path = BindingPath(box);
        if (!InputFormat.IsNumberField(path)) return;

        var text = e.DataObject.GetData(typeof(string)) as string;
        var cleaned = InputFormat.Normalize(text);
        var integer = InputFormat.IsIntegerField(path);
        var proposed = ComposeText(box, cleaned);

        e.CancelCommand();

        if (cleaned.Length == 0 || !InputFormat.IsValidNumber(proposed, integer)) return;
        InsertAtCaret(box, cleaned);
    }

    private void OnBoxLostFocus(object sender, RoutedEventArgs e)
    {
        if (e.OriginalSource is not TextBox box) return;
        var path = BindingPath(box);
        if (!InputFormat.IsNumberField(path)) return;

        var integer = InputFormat.IsIntegerField(path);
        var tidied = InputFormat.Tidy(box.Text, integer);

        if (tidied != box.Text)
        {
            if (tidied.Length == 0)
            {
                // 交给绑定把值清空
                box.Text = "";
                box.GetBindingExpression(TextBox.TextProperty)?.UpdateSource();
            }
            else
            {
                InsertAtCaret(box, tidied, replaceAll: true);
            }
        }

        // 数字里不该留空格
        if (box.Text != box.Text.Trim()) box.Text = box.Text.Trim();
    }

    private static string ComposeText(TextBox box, string insert)
    {
        var text = box.Text ?? "";
        var start = Math.Min(box.SelectionStart, text.Length);
        var end = Math.Clamp(start + box.SelectionLength, start, text.Length);
        return text[..start] + insert + text[end..];
    }

    private static void InsertAtCaret(TextBox box, string insert, bool replaceAll = false)
    {
        var text = box.Text ?? "";
        var start = replaceAll ? 0 : Math.Min(box.SelectionStart, text.Length);
        var end = replaceAll ? text.Length : Math.Clamp(start + box.SelectionLength, start, text.Length);

        var next = text[..start] + insert + text[end..];
        box.Text = next;
        box.CaretIndex = Math.Min(start + insert.Length, next.Length);
        box.GetBindingExpression(TextBox.TextProperty)?.UpdateSource();
    }
}