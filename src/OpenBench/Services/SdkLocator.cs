namespace OpenBench.Services;

// installed sdk
public sealed record SdkInfo(string VersionText, string Folder)
{
    public System.Version Parsed => System.Version.TryParse(VersionText.Split('-')[0], out var v) ? v : new System.Version(0, 0);
    public int Major => Parsed.Major;
    public override string ToString() => VersionText;
}

// sdk discovery
public static class SdkLocator
{
    public static readonly string[] LangVersions = { "default", "latest", "latestMajor", "preview", "7.3", "8.0", "9.0", "10.0", "11.0", "12.0", "13.0", "14.0" };
    public static readonly string[] OutputTypes = { "Exe", "WinExe", "Library" };

    public static IReadOnlyList<SdkInfo> FindSdks(string sdkFolder)
    {
        try
        {
            if (!Directory.Exists(sdkFolder)) return Array.Empty<SdkInfo>();
            return Directory.GetDirectories(sdkFolder)
                .Select(d => new SdkInfo(Path.GetFileName(d), d))
                .Where(s => s.VersionText.Length > 0 && char.IsDigit(s.VersionText[0]) && File.Exists(Path.Combine(s.Folder, "dotnet.dll")))
                .OrderBy(s => s.Parsed).ThenBy(s => s.VersionText, StringComparer.Ordinal).ToList();
        }
        catch { return Array.Empty<SdkInfo>(); }
    }

    // dotnet.exe sits above the sdk folder
    public static string? FindDotnetExe(string sdkFolder)
    {
        try
        {
            var root = Directory.GetParent(Path.TrimEndingDirectorySeparator(Path.GetFullPath(sdkFolder)))?.FullName;
            return root is null ? null : new[] { "dotnet.exe", "dotnet" }.Select(n => Path.Combine(root, n)).FirstOrDefault(File.Exists);
        }
        catch { return null; }
    }

    public static IEnumerable<string> TargetFrameworks(IReadOnlyList<SdkInfo> sdks)
    {
        var max = sdks.Count == 0 ? 8 : sdks.Max(s => s.Major);
        for (var m = 6; m <= max; m++) yield return $"net{m}.0";
        yield return "netstandard2.0";
        yield return "netstandard2.1";
    }

    public static string DefaultLangVersionFor(string tf)
    {
        if (tf.StartsWith("netstandard2.0", StringComparison.OrdinalIgnoreCase)) return "7.3";
        if (tf.StartsWith("netstandard2.1", StringComparison.OrdinalIgnoreCase)) return "8.0";
        var m = Regex.Match(tf, @"^net(\d+)\.\d");
        if (!m.Success || !int.TryParse(m.Groups[1].Value, out var major)) return "latest";
        return major switch { 5 => "9.0", 6 => "10.0", 7 => "11.0", 8 => "12.0", 9 => "13.0", 10 => "14.0", > 10 => "latest", _ => "7.3" };
    }
}
