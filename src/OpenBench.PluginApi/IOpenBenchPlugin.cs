namespace OpenBench.PluginApi;

// plugin contract (install as plugins\<Name>\<Name>.dll)
public interface IOpenBenchPlugin
{
    string Name { get; }
    string Version { get; }
    string Author { get; }
    string Description { get; }
    void Initialize(IOpenBenchHost host);
    IEnumerable<PluginCommand> GetCommands();
    void Shutdown();
}

// menu command
public sealed class PluginCommand(string title, Action execute, string? shortcut = null)
{
    public string Title { get; } = title;
    public Action Execute { get; } = execute;
    public string? Shortcut { get; } = shortcut;
    public bool IsSeparator => Title == "-";
    public static PluginCommand Separator => new("-", static () => { });
}
