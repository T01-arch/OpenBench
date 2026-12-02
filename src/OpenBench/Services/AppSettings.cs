namespace OpenBench.Services;

// user settings (%APPDATA%\OpenBench\settings.json)
public sealed class AppSettings
{
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    public string SdkFolder { get; set; } = DefaultSdkFolder();
    public string DefaultSdkVersion { get; set; } = "";
    public string EditorFontName { get; set; } = "Consolas";
    public float EditorFontSize { get; set; } = 10f;
    public string ProjectsFolder { get; set; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "OpenBench Projects");
    public List<string> RecentProjects { get; set; } = new();

    public static string SettingsDirectory => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "OpenBench");
    private static string SettingsFile => Path.Combine(SettingsDirectory, "settings.json");

    public static string DefaultSdkFolder()
    {
        var pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        return Path.Combine(string.IsNullOrEmpty(pf) ? @"C:\Program Files" : pf, "dotnet", "sdk");
    }

    public static AppSettings Load()
    {
        try { if (File.Exists(SettingsFile)) return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(SettingsFile), Json) ?? new(); }
        catch { }
        return new();
    }

    public void Save()
    {
        try { Directory.CreateDirectory(SettingsDirectory); File.WriteAllText(SettingsFile, JsonSerializer.Serialize(this, Json)); }
        catch { }
    }

    public void AddRecent(string path)
    {
        RecentProjects.RemoveAll(p => string.Equals(p, path, StringComparison.OrdinalIgnoreCase));
        RecentProjects.Insert(0, path);
        if (RecentProjects.Count > 10) RecentProjects.RemoveRange(10, RecentProjects.Count - 10);
        Save();
    }
}
