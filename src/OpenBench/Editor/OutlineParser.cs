namespace OpenBench.Editor;

public sealed record OutlineItem(string Kind, string Name, int Line, bool IsType);

// outline (regex based)
public static class OutlineParser
{
    private const string Mods = @"(?:(?:public|private|protected|internal|static|sealed|abstract|partial|readonly|unsafe|file|ref|virtual|override|async|extern|new)\s+)";
    private const string Ret = @"[\w\.\?\[\],]+(?:\s*<[^>]*>)?[\?\[\]]*";
    private static readonly Regex TypeRegex = new(@"^\s*(?:\[[^\]]*\]\s*)*" + Mods + @"*(?<kind>class|interface|struct|record|enum)\s+(?:class\s+|struct\s+)?(?<name>\w+)", RegexOptions.Compiled);
    private static readonly Regex MethodRegex = new(@"^\s*" + Mods + @"+(?:" + Ret + @"\s+)?(?<name>\w+)\s*(?:<[^>]*>)?\s*\((?<args>[^\)]*)", RegexOptions.Compiled);
    private static readonly Regex PropertyRegex = new(@"^\s*" + Mods + @"+(?<ret>" + Ret + @")\s+(?<name>\w+)\s*(?:\{|=>)", RegexOptions.Compiled);
    private static readonly HashSet<string> NotNames = new() { "if", "for", "foreach", "while", "switch", "catch", "using", "lock", "return", "new", "nameof", "typeof" };

    public static List<OutlineItem> Parse(string text)
    {
        var items = new List<OutlineItem>();
        var lines = text.Split('\n');
        for (var i = 0; i < lines.Length; i++)
        {
            if (TypeRegex.Match(lines[i]) is { Success: true } t)
                items.Add(new(t.Groups["kind"].Value, t.Groups["name"].Value, i + 1, true));
            else if (MethodRegex.Match(lines[i]) is { Success: true } m && !NotNames.Contains(m.Groups["name"].Value))
                items.Add(new("method", $"{m.Groups["name"].Value}({ParamTypes(m.Groups["args"].Value)})", i + 1, false));
            else if (PropertyRegex.Match(lines[i]) is { Success: true } p && !NotNames.Contains(p.Groups["name"].Value))
                items.Add(new("property", $"{p.Groups["name"].Value} : {p.Groups["ret"].Value}", i + 1, false));
        }

        return items;
    }

    // "string a, int b" -> "string, int"
    private static string ParamTypes(string args) => args.Trim().Length == 0 ? "" : string.Join(", ", args.Split(',').Select(a =>
    {
        var parts = a.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return parts.Length >= 2 ? string.Join(" ", parts[..^1]) : a.Trim();
    }));
}
