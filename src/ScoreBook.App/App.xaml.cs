using System.IO;
using System.Windows;
using System.Windows.Threading;
using ScoreBook.App.Services;

namespace ScoreBook.App;

public partial class App : Application
{
    public static AppSettings Settings { get; private set; } = new();

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        DispatcherUnhandledException += OnUnhandled;
        Settings = AppSettingsService.Load();

        // 支持命令行指定数据文件：ScoreBook.exe --file D:\某处\scorebook.json
        var args = e.Args ?? Array.Empty<string>();
        for (var i = 0; i < args.Length - 1; i++)
        {
            if (string.Equals(args[i], "--file", StringComparison.OrdinalIgnoreCase))
                Settings.LastFilePath = args[i + 1];
        }

        ThemeService.Apply(Settings.Theme);

        if (args.Length > 0 && string.Equals(args[0], "--selftest", StringComparison.OrdinalIgnoreCase))
        {
            var dataPath = args.Length > 1 ? args[1] : ScoreBook.Core.Paths.DefaultBookPath();
            var outDir = args.Length > 2 ? args[2] : AppContext.BaseDirectory;
            Directory.CreateDirectory(outDir);
            var code = ScoreBook.App.SelfTest.Run(dataPath, outDir);
            Shutdown(code);
            return;
        }

        var window = new MainWindow();
        MainWindow = window;
        window.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        AppSettingsService.Save(Settings);
        base.OnExit(e);
    }

    private void OnUnhandled(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        MessageBox.Show("发生未处理的错误：\n" + e.Exception.Message, "成绩册", MessageBoxButton.OK, MessageBoxImage.Error);
        e.Handled = true;
    }
}
