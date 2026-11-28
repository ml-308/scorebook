using System.Windows;
using Microsoft.Win32;

namespace ScoreBook.App.Services;

public static class ThemeService
{
    public static string Current { get; private set; } = "light";

    public static void Apply(string mode)
    {
        var dark = mode switch
        {
            "dark" => true,
            "light" => false,
            _ => IsSystemDark()
        };

        Current = dark ? "dark" : "light";
        var uri = new Uri("Themes/" + (dark ? "Dark" : "Light") + ".xaml", UriKind.Relative);
        var dict = new ResourceDictionary { Source = uri };

        var merged = Application.Current.Resources.MergedDictionaries;
        if (merged.Count > 0) merged[0] = dict;
        else merged.Add(dict);

        if (Application.Current.MainWindow is { } w)
            w.Background = (System.Windows.Media.Brush)Application.Current.Resources["BgPage"];
    }

    private static bool IsSystemDark()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return key?.GetValue("AppsUseLightTheme") is int v && v == 0;
        }
        catch { return false; }
    }
}
