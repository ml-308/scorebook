namespace ScoreBook.Core;

public static class Paths
{
    public const string AppFolderName = "成绩册";
    public const string DefaultFileName = "scorebook.json";

    public static string DocumentsRoot()
    {
        var docs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        if (string.IsNullOrWhiteSpace(docs)) docs = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        return Path.Combine(docs, AppFolderName);
    }

    public static string DefaultBookPath() => Path.Combine(DocumentsRoot(), DefaultFileName);

    public static string SettingsPath()
    {
        var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ScoreBook");
        return Path.Combine(dir, "settings.json");
    }

    public static string FallbackSettingsPath() => Path.Combine(AppContext.BaseDirectory, "settings.json");
}
