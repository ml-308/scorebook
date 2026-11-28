using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using ScoreBook.App.ViewModels;

namespace ScoreBook.App;

public partial class MainWindow : Window
{
    private readonly MainViewModel _vm;

    public MainWindow()
    {
        InitializeComponent();
        _vm = new MainViewModel();
        DataContext = _vm;
        RestoreWindowBounds();
        Closing += OnClosing;
        PreviewKeyDown += OnKeyDown;
        _vm.PropertyChanged += OnVmPropertyChanged;
    }

    /// <summary>面板打开时从右侧滑入 250ms（缓动与页面其它动效一致）。</summary>
    private void OnVmPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(MainViewModel.IsPanelOpen) || !_vm.IsPanelOpen) return;

        var transform = new TranslateTransform(28, 0);
        EditPanel.RenderTransform = transform;
        EditPanel.Opacity = 0;

        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        transform.BeginAnimation(TranslateTransform.XProperty,
            new DoubleAnimation(28, 0, TimeSpan.FromMilliseconds(250)) { EasingFunction = ease });
        EditPanel.BeginAnimation(OpacityProperty,
            new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(200)) { EasingFunction = ease });
    }

    /// <summary>恢复上次的窗口大小/位置，并保证不会跑到屏幕外面。</summary>
    private void RestoreWindowBounds()
    {
        var s = App.Settings;
        var area = SystemParameters.WorkArea;

        if (s.WindowWidth is double w && s.WindowHeight is double h && w >= MinWidth && h >= MinHeight)
        {
            Width = Math.Min(w, area.Width);
            Height = Math.Min(h, area.Height);
        }

        if (s.WindowLeft is double l && s.WindowTop is double t
            && l > area.Left - 8 && t > area.Top - 8
            && l < area.Right - 120 && t < area.Bottom - 120)
        {
            WindowStartupLocation = WindowStartupLocation.Manual;
            Left = l;
            Top = t;
        }

        if (s.WindowMaximized) WindowState = WindowState.Maximized;
    }

    private void SaveWindowBounds()
    {
        var s = App.Settings;
        var bounds = WindowState == WindowState.Maximized && !double.IsNaN(RestoreBounds.Width)
            ? RestoreBounds
            : new Rect(Left, Top, Width, Height);

        s.WindowWidth = bounds.Width;
        s.WindowHeight = bounds.Height;
        s.WindowLeft = bounds.Left;
        s.WindowTop = bounds.Top;
        s.WindowMaximized = WindowState == WindowState.Maximized;
    }

    private void OnClosing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        try { SaveWindowBounds(); } catch { }
        try { _vm.SaveBeforeExit(); } catch { }
        try { Services.AppSettingsService.Save(App.Settings); } catch { }
    }

    private void OnKeyDown(object sender, KeyEventArgs e)
    {
        if (e.KeyboardDevice.Modifiers == ModifierKeys.Control)
        {
            switch (e.Key)
            {
                case Key.N: _vm.NewExamCommand.Execute(null); e.Handled = true; break;
                case Key.S: _vm.SaveNowCommand.Execute(null); e.Handled = true; break;
                case Key.Z: _vm.UndoCommand.Execute(null); e.Handled = true; break;
                case Key.F: FocusSearch(); e.Handled = true; break;
            }
        }
        else if (e.Key == Key.Enter && e.KeyboardDevice.Modifiers == ModifierKeys.Control && _vm.IsPanelOpen)
        {
            _vm.SaveEditCommand.Execute(null);
            e.Handled = true;
        }
        else if (e.Key == Key.Escape && _vm.IsPanelOpen)
        {
            _vm.CancelEditCommand.Execute(null);
            e.Handled = true;
        }
    }

    private void FocusSearch()
    {
        _vm.CurrentPage = "records";
        if (FindName("RecordsHost") is Views.RecordsView records) records.FocusSearch();
    }

    private void TitleBar_MouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 2) { ToggleMaximize(); return; }
        if (e.ButtonState == MouseButtonState.Pressed) DragMove();
    }

    private void Scrim_MouseDown(object sender, MouseButtonEventArgs e) => _vm.CancelEditCommand.Execute(null);

    private void Minimize_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void Maximize_Click(object sender, RoutedEventArgs e) => ToggleMaximize();

    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    private void ToggleMaximize()
        => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
}