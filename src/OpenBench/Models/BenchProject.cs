namespace OpenBench.Models;

public enum ReferenceKind { Package, Assembly, Project }

// reference / include entry
public sealed class BenchReference
{
    public ReferenceKind Kind { get; set; }
    public string Name { get; set; } = "";
    public string Version { get; set; } = "";
    public string Path { get; set; } = "";

    [JsonIgnore]
    public string Display => Kind switch
    {
        ReferenceKind.Package => $"{Name} ({Version})",
        ReferenceKind.Assembly => $"{Name}.dll",
        _ => System.IO.Path.GetFileName(Path),
    };
}

// project file (.obproj)
public sealed class BenchProject
{
    public const string Extension = ".obproj";
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true, Converters = { new JsonStringEnumConverter() } };

    public int FormatVersion { get; set; } = 1;
    public string Name { get; set; } = "App";
    public string OutputType { get; set; } = "Exe";
    public string TargetFramework { get; set; } = "net8.0";
    public string LangVersion { get; set; } = "default";
    public string SdkVersion { get; set; } = "";
    public bool Nullable { get; set; } = true;
    public bool AllowUnsafe { get; set; }
    public bool UseWindowsForms { get; set; }
    public List<string> Files { get; set; } = new();
    public List<BenchReference> References { get; set; } = new();
    public List<string> GlobalUsings { get; set; } = new();

    [JsonIgnore] public string FilePath { get; set; } = "";
    [JsonIgnore] public string ProjectDirectory => Path.GetDirectoryName(FilePath) ?? "";
    [JsonIgnore] public string SafeName => MakeIdentifier(Name);

    public static BenchProject Load(string path)
    {
        var p = JsonSerializer.Deserialize<BenchProject>(File.ReadAllText(path), Json) ?? throw new InvalidDataException("Invalid project file.");
        p.FilePath = Path.GetFullPath(path);
        return p;
    }

    public void Save() => File.WriteAllText(FilePath, JsonSerializer.Serialize(this, Json));

    public string GetAbsolutePath(string rel) => Path.GetFullPath(Path.Combine(ProjectDirectory, rel));

    public string AddFile(string abs)
    {
        var rel = Path.GetRelativePath(ProjectDirectory, Path.GetFullPath(abs));
        if (!Files.Contains(rel, StringComparer.OrdinalIgnoreCase)) Files.Add(rel);
        return rel;
    }

    public void RemoveFile(string abs)
    {
        var full = Path.GetFullPath(abs);
        Files.RemoveAll(f => string.Equals(GetAbsolutePath(f), full, StringComparison.OrdinalIgnoreCase));
    }

    public static string MakeIdentifier(string text)
    {
        var r = new string(text.Select(c => char.IsLetterOrDigit(c) || c == '_' ? c : '_').ToArray());
        return r.Length == 0 || char.IsDigit(r[0]) ? "_" + r : r;
    }
}
