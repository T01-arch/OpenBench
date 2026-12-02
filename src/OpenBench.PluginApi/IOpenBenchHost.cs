namespace OpenBench.PluginApi;

// host services (UI thread, "\n" line endings)
public interface IOpenBenchHost
{
    string HostVersion { get; }
    string PluginConfigDirectory { get; }
    string? ProjectFilePath { get; }
    IReadOnlyList<string> ProjectFiles { get; }
    string? ActiveDocumentPath { get; }
    string? GetActiveDocumentText();
    void SetActiveDocumentText(string text);
    string GetSelectedText();
    void ReplaceSelection(string text);
    void OpenDocument(string path);
    void Log(string message);
    void ShowMessage(string message, string title = "OpenBench");
    event EventHandler<DocumentEventArgs>? DocumentOpened;
    event EventHandler<DocumentEventArgs>? DocumentSaved;
    event EventHandler<DocumentEventArgs>? ActiveDocumentChanged;
    event EventHandler<BuildEventArgs>? BuildStarted;
    event EventHandler<BuildEventArgs>? BuildFinished;
}

// event args
public sealed class DocumentEventArgs(string path) : EventArgs
{
    public string Path { get; } = path;
}

public sealed class BuildEventArgs(string projectFilePath, bool success, int errors, int warnings) : EventArgs
{
    public string ProjectFilePath { get; } = projectFilePath;
    public bool Success { get; } = success;
    public int Errors { get; } = errors;
    public int Warnings { get; } = warnings;
}
