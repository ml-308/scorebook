using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ScoreBook.Core;

public sealed class LoadResult
{
    public ScoreBookData Data { get; init; } = new();
    public bool RecoveredFromBackup { get; init; }
    public string? BackupPath { get; init; }
    public string? Error { get; init; }
    public bool FileExisted { get; init; }
}

/// <summary>单文件 JSON 存储：原子写入 + 备份轮转 + 损坏恢复。</summary>
public static class BookStore
{
    public const int BackupKeep = 10;

    public static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter() }
    };

    public static string BackupPath(string path, int index) => $"{path}.bak.{index}";

    public static LoadResult Load(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return new LoadResult { Error = "未指定数据文件路径" };

        if (!File.Exists(path))
            return new LoadResult { FileExisted = false };

        try
        {
            var json = File.ReadAllText(path, Encoding.UTF8);
            var data = JsonSerializer.Deserialize<ScoreBookData>(json, JsonOptions) ?? new ScoreBookData();
            data.Exams ??= new();
            foreach (var e in data.Exams)
            {
                e.Subjects ??= new();
                e.RefreshAll();
            }
            return new LoadResult { Data = data, FileExisted = true };
        }
        catch (Exception ex)
        {
            // 损坏：尝试从最近的备份恢复，绝不覆盖原文件
            for (var i = 1; i <= BackupKeep; i++)
            {
                var bak = BackupPath(path, i);
                if (!File.Exists(bak)) continue;
                try
                {
                    var json = File.ReadAllText(bak, Encoding.UTF8);
                    var data = JsonSerializer.Deserialize<ScoreBookData>(json, JsonOptions);
                    if (data is null) continue;
                    foreach (var e in data.Exams) e.RefreshAll();
                    return new LoadResult
                    {
                        Data = data,
                        RecoveredFromBackup = true,
                        BackupPath = bak,
                        FileExisted = true,
                        Error = "原文件无法解析：" + ex.Message
                    };
                }
                catch { /* 继续尝试更早的备份 */ }
            }

            return new LoadResult { FileExisted = true, Error = "数据文件已损坏且没有可用备份：" + ex.Message };
        }
    }

    /// <summary>原子写入：先写临时文件，再用替换操作落盘；成功前轮转旧备份。</summary>
    public static void Save(string path, ScoreBookData data, bool rotateBackup = true)
    {
        if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("数据文件路径为空", nameof(path));

        var dir = Path.GetDirectoryName(Path.GetFullPath(path));
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

        data.UpdatedAt = DateTimeOffset.Now;
        var json = JsonSerializer.Serialize(data, JsonOptions);

        var tmp = path + ".tmp";
        File.WriteAllText(tmp, json, new UTF8Encoding(false));

        if (File.Exists(path))
        {
            if (rotateBackup) RotateBackups(path);
            try
            {
                File.Replace(tmp, path, null, true);
            }
            catch (PlatformNotSupportedException)
            {
                File.Delete(path);
                File.Move(tmp, path);
            }
            catch (IOException)
            {
                File.Copy(tmp, path, true);
                File.Delete(tmp);
            }
        }
        else
        {
            File.Move(tmp, path);
        }
    }

    private static void RotateBackups(string path)
    {
        try
        {
            var oldest = BackupPath(path, BackupKeep);
            if (File.Exists(oldest)) File.Delete(oldest);
            for (var i = BackupKeep - 1; i >= 1; i--)
            {
                var src = BackupPath(path, i);
                if (File.Exists(src)) File.Move(src, BackupPath(path, i + 1), true);
            }
            File.Copy(path, BackupPath(path, 1), true);
        }
        catch { /* 备份失败不影响主流程 */ }
    }

    public static IReadOnlyList<(string Path, DateTime Time, long Size)> ListBackups(string path)
    {
        var list = new List<(string, DateTime, long)>();
        for (var i = 1; i <= BackupKeep; i++)
        {
            var bak = BackupPath(path, i);
            if (!File.Exists(bak)) continue;
            var fi = new FileInfo(bak);
            list.Add((bak, fi.LastWriteTime, fi.Length));
        }
        return list;
    }
}
