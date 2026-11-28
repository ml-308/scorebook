using System.Diagnostics;
using System.Net.Http;
using System.Text.Json;

namespace ScoreBook.App.Services;

public sealed class UpdateInfo
{
    public bool HasUpdate { get; init; }
    public string CurrentVersion { get; init; } = "";
    public string LatestVersion { get; init; } = "";
    public string ReleaseUrl { get; init; } = "";
    public string DownloadUrl { get; init; } = "";
    public string Notes { get; init; } = "";
    public string? Error { get; init; }
}

/// <summary>检查 GitHub Release 是否有新版本（只读请求，不下载、不上报任何数据）。</summary>
public static class UpdateService
{
    public const string RepoOwner = "ml-308";
    public const string RepoName = "scorebook";

    public static string CurrentVersion =>
        typeof(UpdateService).Assembly.GetName().Version is { } v
            ? $"{v.Major}.{v.Minor}.{Math.Max(0, v.Build)}"
            : "1.0.0";

    public static async Task<UpdateInfo> CheckAsync(CancellationToken token = default)
    {
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(12) };
            http.DefaultRequestHeaders.UserAgent.ParseAdd("ScoreBook/" + CurrentVersion);
            http.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");

            var url = $"https://api.github.com/repos/{RepoOwner}/{RepoName}/releases/latest";
            using var response = await http.GetAsync(url, token);

            if (!response.IsSuccessStatusCode)
            {
                return new UpdateInfo
                {
                    CurrentVersion = CurrentVersion,
                    Error = response.StatusCode == System.Net.HttpStatusCode.NotFound
                        ? "还没有发布任何版本"
                        : $"GitHub 返回 {(int)response.StatusCode}"
                };
            }

            var json = await response.Content.ReadAsStringAsync(token);
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            var tag = root.TryGetProperty("tag_name", out var t) ? t.GetString() ?? "" : "";
            var htmlUrl = root.TryGetProperty("html_url", out var h) ? h.GetString() ?? "" : "";
            var body = root.TryGetProperty("body", out var b) ? b.GetString() ?? "" : "";
            var latest = tag.TrimStart('v', 'V');

            var download = "";
            if (root.TryGetProperty("assets", out var assets) && assets.ValueKind == JsonValueKind.Array)
            {
                foreach (var asset in assets.EnumerateArray())
                {
                    var name = asset.TryGetProperty("name", out var n) ? n.GetString() ?? "" : "";
                    if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                    {
                        download = asset.TryGetProperty("browser_download_url", out var d) ? d.GetString() ?? "" : "";
                        break;
                    }
                }
            }

            return new UpdateInfo
            {
                HasUpdate = IsNewer(latest, CurrentVersion),
                CurrentVersion = CurrentVersion,
                LatestVersion = latest,
                ReleaseUrl = htmlUrl,
                DownloadUrl = download,
                Notes = Shorten(body)
            };
        }
        catch (TaskCanceledException)
        {
            return new UpdateInfo { CurrentVersion = CurrentVersion, Error = "检查超时，请稍后再试" };
        }
        catch (Exception ex)
        {
            return new UpdateInfo { CurrentVersion = CurrentVersion, Error = "无法连接 GitHub：" + ex.Message };
        }
    }

    private static bool IsNewer(string latest, string current)
    {
        if (!TryParse(latest, out var l)) return false;
        if (!TryParse(current, out var c)) return true;
        return l > c;
    }

    private static bool TryParse(string text, out Version version)
    {
        version = new Version(0, 0, 0);
        var core = text.Split('-', '+')[0];
        var parts = core.Split('.');
        if (parts.Length == 0) return false;

        var nums = new int[3];
        for (var i = 0; i < Math.Min(3, parts.Length); i++)
            if (!int.TryParse(parts[i], out nums[i])) return false;

        version = new Version(nums[0], nums[1], nums[2]);
        return true;
    }

    private static string Shorten(string body)
    {
        if (string.IsNullOrWhiteSpace(body)) return "";
        var lines = body.Replace("\r", "").Split('\n')
            .Where(l => !l.TrimStart().StartsWith('#') && !string.IsNullOrWhiteSpace(l))
            .Take(6);
        var text = string.Join("\n", lines).Trim();
        return text.Length > 260 ? text.Substring(0, 260) + "…" : text;
    }

    public static void OpenUrl(string url)
    {
        try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
        catch { }
    }
}
