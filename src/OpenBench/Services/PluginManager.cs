namespace OpenBench.Services;

public sealed class LoadedPlugin(string dllPath)
{
    public string DllPath { get; } = dllPath;
    public IOpenBenchPlugin? Instance { get; set; }
    public string? Error { get; set; }
    public List<PluginCommand> Commands { get; } = new();
}

// plugin loader (plugins\<Name>\<Name>.dll, "Config" reserved)
public sealed class PluginManager
{
    public List<LoadedPlugin> Plugins { get; } = new();
    public static string PluginsDirectory => Path.Combine(AppContext.BaseDirectory, "plugins");
    public static string ConfigDirectory => Path.Combine(AppSettings.SettingsDirectory, "plugins", "Config");

    public void LoadAll(IOpenBenchHost host)
    {
        Directory.CreateDirectory(PluginsDirectory);
        foreach (var dir in Directory.GetDirectories(PluginsDirectory).OrderBy(d => d, StringComparer.OrdinalIgnoreCase))
        {
            var name = Path.GetFileName(dir);
            var dll = Path.Combine(dir, name + ".dll");
            if (!name.Equals("Config", StringComparison.OrdinalIgnoreCase) && File.Exists(dll)) LoadOne(dll, host);
        }
    }

    private void LoadOne(string dll, IOpenBenchHost host)
    {
        var lp = new LoadedPlugin(dll);
        Plugins.Add(lp);
        try
        {
            var type = new PluginLoadContext(dll).LoadFromAssemblyPath(dll).GetTypes().FirstOrDefault(t =>
                typeof(IOpenBenchPlugin).IsAssignableFrom(t) && !t.IsAbstract && !t.IsInterface && t.GetConstructor(Type.EmptyTypes) != null);
            if (type is null) { lp.Error = "No public class implementing IOpenBenchPlugin with a parameterless constructor."; return; }
            var plugin = (IOpenBenchPlugin)Activator.CreateInstance(type)!;
            plugin.Initialize(host);
            lp.Instance = plugin;
            lp.Commands.AddRange(plugin.GetCommands() ?? Enumerable.Empty<PluginCommand>());
        }
        catch (ReflectionTypeLoadException ex) { lp.Error = string.Join("; ", ex.LoaderExceptions.Select(e => e?.Message).Distinct()); }
        catch (Exception ex) { lp.Error = ex.Message; }
    }

    public void ShutdownAll()
    {
        foreach (var p in Plugins)
        {
            try { p.Instance?.Shutdown(); } catch { }
        }
    }
}

// one load context per plugin, api shared with host
internal sealed class PluginLoadContext : AssemblyLoadContext
{
    private static readonly string ApiName = typeof(IOpenBenchPlugin).Assembly.GetName().Name!;
    private readonly AssemblyDependencyResolver? _resolver;
    private readonly string _folder;

    public PluginLoadContext(string pluginPath) : base(Path.GetFileNameWithoutExtension(pluginPath))
    {
        _folder = Path.GetDirectoryName(pluginPath)!;
        try { _resolver = new AssemblyDependencyResolver(pluginPath); } catch { }
    }

    protected override Assembly? Load(AssemblyName name)
    {
        if (name.Name == ApiName) return null;
        var path = _resolver?.ResolveAssemblyToPath(name);
        if (path is null && name.Name != null && File.Exists(Path.Combine(_folder, name.Name + ".dll"))) path = Path.Combine(_folder, name.Name + ".dll");
        return path != null ? LoadFromAssemblyPath(path) : null;
    }

    protected override IntPtr LoadUnmanagedDll(string name) =>
        _resolver?.ResolveUnmanagedDllToPath(name) is { } path ? LoadUnmanagedDllFromPath(path) : IntPtr.Zero;
}
