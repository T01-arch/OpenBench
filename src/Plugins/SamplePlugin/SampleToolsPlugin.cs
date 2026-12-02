namespace SamplePlugin;

// sample plugin
public sealed class SampleToolsPlugin : IOpenBenchPlugin
{
    private IOpenBenchHost _host = null!;

    public string Name => "Sample Tools";
    public string Version => "1.0.0";
    public string Author => "OpenBench";
    public string Description => "Example plugin: file header, sort lines, project statistics.";

    public void Initialize(IOpenBenchHost host) => (_host = host).BuildFinished += OnBuildFinished;
    public void Shutdown() => _host.BuildFinished -= OnBuildFinished;

    public IEnumerable<PluginCommand> GetCommands() => new[]
    {
        new PluginCommand("Insert file header", InsertHeader, "Ctrl+Shift+H"),
        new PluginCommand("Sort selected lines", SortSelectedLines),
        PluginCommand.Separator,
        new PluginCommand("Project statistics", ShowStatistics),
        new PluginCommand("About Sample Tools", () => _host.ShowMessage(Description, Name)),
    };

    // commands
    private void InsertHeader()
    {
        if (_host.GetActiveDocumentText() is not { } text) { _host.ShowMessage("Open a file first.", Name); return; }
        const string line = "// -----------------------------------------------------------------------\n";
        _host.SetActiveDocumentText($"{line}// {Path.GetFileName(_host.ActiveDocumentPath ?? "")}\n// Created {DateTime.Now:yyyy-MM-dd} by {Environment.UserName}\n{line}\n{text}");
    }

    private void SortSelectedLines()
    {
        var selected = _host.GetSelectedText();
        if (selected.Length == 0) _host.ShowMessage("Select some lines first.", Name);
        else _host.ReplaceSelection(string.Join("\n", selected.Split('\n').OrderBy(l => l, StringComparer.Ordinal)));
    }

    private void ShowStatistics()
    {
        if (_host.ProjectFilePath is null) { _host.ShowMessage("No project is open.", Name); return; }
        var files = _host.ProjectFiles.Where(File.Exists).ToList();
        _host.ShowMessage($"{Path.GetFileName(_host.ProjectFilePath)}\n\n{files.Count} file(s)\n{files.Sum(f => File.ReadLines(f).Count()):N0} line(s)", Name);
    }

    // events
    private void OnBuildFinished(object? sender, BuildEventArgs e) =>
        _host.Log($"[Sample Tools] Build {(e.Success ? "succeeded" : "failed")}: {e.Errors} error(s), {e.Warnings} warning(s).");
}
