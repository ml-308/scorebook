using System.IO;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace ScoreBook.App.Services;

public sealed class AppSettings
{
    public string? LastFilePath { get; set; }
    public string Theme { get; set; } = "system";
    public bool BackupEnabled { get; set; } = true;
    public List<string> RecentFiles { get; set; } = new();

    // 窗口记忆
    public double? WindowWidth { get; set; }
    public double? WindowHeight { get; set; }
    public double? WindowLeft { get; set; }
    public double? WindowTop { get; set; }
    public bool WindowMaximized { get; set; }
}

public static class AppSettingsService
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    public static string Path { get; private set; } = ScoreBook.Core.Paths.SettingsPath();

    public static AppSettings Load()
    {
        foreach (var candidate in new[] { ScoreBook.Core.Paths.SettingsPath(), ScoreBook.Core.Paths.FallbackSettingsPath() })
        {
            try
            {
                if (!File.Exists(candidate)) continue;
                var json = File.ReadAllText(candidate);
                var s = JsonSerializer.Deserialize<AppSettings>(json, Options);
                if (s is not null) { Path = candidate; return s; }
            }
            catch { }
        }
        return new AppSettings();
    }

    public static void Save(AppSettings settings)
    {
        foreach (var candidate in new[] { Path, ScoreBook.Core.Paths.FallbackSettingsPath() })
        {
            try
            {
                var dir = System.IO.Path.GetDirectoryName(candidate);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(candidate, JsonSerializer.Serialize(settings, Options));
                Path = candidate;
                return;
            }
            catch { }
        }
    }
}
