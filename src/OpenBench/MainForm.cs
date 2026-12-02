namespace OpenBench;

// main form (also the plugin host)
public sealed class MainForm : Form, IOpenBenchHost
{
    private static Icon? _appIcon;
    public static Icon AppIcon => _appIcon ??= Assembly.GetExecutingAssembly().GetManifestResourceStream("OpenBench.ico") is { } s ? new Icon(s) : SystemIcons.Application;

    private readonly AppSettings _settings = AppSettings.Load();
    private readonly ProjectBuilder _builder = new();
    private readonly PluginManager _plugins = new();
    private readonly string? _startupPath;
    private BenchProject? _project;
    private bool _building, _updatingCombos;
    private string _lastSearch = "";

    // controls
    private readonly MenuStrip _menu = new();
    private readonly ToolStrip _toolbar = new() { GripStyle = ToolStripGripStyle.Hidden, Padding = new Padding(4, 2, 4, 2) };
    private readonly StatusStrip _status = new();
    private readonly ToolStripStatusLabel _statusText = new() { Spring = true, TextAlign = ContentAlignment.MiddleLeft, Text = "Ready" },
        _statusPos = new() { AutoSize = false, Width = 120 }, _statusSdk = new();
    private readonly SplitContainer _outerSplit = new() { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal, FixedPanel = FixedPanel.Panel2 },
        _leftSplit = new() { Dock = DockStyle.Fill, FixedPanel = FixedPanel.Panel1 }, _rightSplit = new() { Dock = DockStyle.Fill, FixedPanel = FixedPanel.Panel2 };
    private readonly TreeView _explorer = new() { Dock = DockStyle.Fill, BorderStyle = BorderStyle.None, HideSelection = false, ShowNodeToolTips = true },
        _outline = new() { Dock = DockStyle.Fill, BorderStyle = BorderStyle.None, HideSelection = false };
    private readonly TabControl _editorTabs = new() { Dock = DockStyle.Fill, ShowToolTips = true }, _bottomTabs = new() { Dock = DockStyle.Fill };
    private readonly TabPage _problemsPage = new("Problems"), _consolePage = new("Console");
    private readonly ListView _problems = new() { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, BorderStyle = BorderStyle.None };
    private readonly TextBox _console = new()
    {
        Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, MaxLength = 0, ScrollBars = ScrollBars.Both, WordWrap = false,
        BorderStyle = BorderStyle.None, BackColor = Color.White, Font = new Font("Consolas", 9.5f),
    };
    private readonly ToolStripMenuItem _pluginsMenu = new("&Plugins"), _recentMenu = new("Recent Projects");
    private readonly ToolStripComboBox _tfCombo = new() { DropDownStyle = ComboBoxStyle.DropDownList, AutoSize = false, Width = 120, ToolTipText = "Target framework" },
        _langCombo = new() { DropDownStyle = ComboBoxStyle.DropDownList, AutoSize = false, Width = 90, ToolTipText = "C# language version" };
    private readonly List<ToolStripItem> _needsProject = new(), _buildCommands = new();

    public MainForm(string? startupPath)
    {
        _startupPath = startupPath;
        Text = "OpenBench";
        Size = new Size(1280, 820);
        MinimumSize = new Size(800, 500);
        StartPosition = FormStartPosition.CenterScreen;
        Icon = AppIcon;
        AllowDrop = true;

        BuildMenu();
        BuildToolbar();
        BuildLayout();
        _status.Items.AddRange(new ToolStripItem[] { _statusText, _statusPos, _statusSdk });
        Controls.AddRange(new Control[] { _outerSplit, _toolbar, _menu, _status }); // last added docks first
        MainMenuStrip = _menu;

        _builder.Output += AppendConsole;
        Load += OnLoad;
        Shown += (_, _) => ResetLayout();
        FormClosing += OnFormClosing;
        DragEnter += (_, e) => e.Effect = e.Data?.GetDataPresent(DataFormats.FileDrop) == true ? DragDropEffects.Copy : DragDropEffects.None;
        DragDrop += (_, e) => { if (e.Data?.GetData(DataFormats.FileDrop) is string[] files) foreach (var f in files) OpenPath(f); };
        UpdateProjectState();
    }

    // ---- plugin host ----
    public event EventHandler<DocumentEventArgs>? DocumentOpened, DocumentSaved, ActiveDocumentChanged;
    public event EventHandler<BuildEventArgs>? BuildStarted, BuildFinished;
    public string HostVersion => Application.ProductVersion.Split('+')[0];
    public string PluginConfigDirectory => Directory.CreateDirectory(PluginManager.ConfigDirectory).FullName;
    public string? ProjectFilePath => _project?.FilePath;
    public IReadOnlyList<string> ProjectFiles => _project is null ? Array.Empty<string>() : _project.Files.Select(_project.GetAbsolutePath).ToList();
    public string? ActiveDocumentPath => ActiveEditor?.FilePath;
    public string? GetActiveDocumentText() => ActiveEditor?.Box.Text;
    public void SetActiveDocumentText(string text) => ActiveEditor?.SetAllText(text);
    public string GetSelectedText() => ActiveEditor?.Box.SelectedText ?? "";
    public void ReplaceSelection(string text) => ActiveEditor?.ReplaceSelection(text);
    public void OpenDocument(string path) => OpenEditor(path);
    public void Log(string message) => AppendConsole(message);
    public void ShowMessage(string message, string title = "OpenBench") => MessageBox.Show(this, message, title, MessageBoxButtons.OK, MessageBoxIcon.Information);

    // ---- menus ----
    private ToolStripMenuItem Item(string text, Action onClick, Keys keys = Keys.None, bool needsProject = false, string? keyDisplay = null, bool build = false)
    {
        var item = new ToolStripMenuItem(text, null, (_, _) => onClick()) { ShortcutKeys = keys, ShortcutKeyDisplayString = keyDisplay };
        (build ? _buildCommands : needsProject ? _needsProject : null)?.Add(item);
        return item;
    }

    private void BuildMenu()
    {
        // file menu
        var file = new ToolStripMenuItem("&File");
        file.DropDownItems.AddRange(new ToolStripItem[]
        {
            Item("New &Project…", NewProject, Keys.Control | Keys.Shift | Keys.N),
            Item("&Open Project…", OpenProjectDialog, Keys.Control | Keys.Shift | Keys.O),
            _recentMenu,
            new ToolStripSeparator(),
            Item("&New C# File…", NewFile, Keys.Control | Keys.N, needsProject: true),
            Item("Add &Existing File…", AddExistingFiles, needsProject: true),
            Item("Open &File…", OpenFileDialogCommand, Keys.Control | Keys.O),
            new ToolStripSeparator(),
            Item("&Save", SaveActive, Keys.Control | Keys.S),
            Item("Save A&ll", SaveAll, Keys.Control | Keys.Shift | Keys.S),
            Item("&Close Editor", CloseActiveEditor, Keys.Control | Keys.W),
            Item("Close P&roject", () => CloseProject(), needsProject: true),
            new ToolStripSeparator(),
            Item("E&xit", Close),
        });

        // edit menu
        var edit = new ToolStripMenuItem("&Edit");
        edit.DropDownItems.AddRange(new ToolStripItem[]
        {
            Item("&Undo", () => EditCommand(e => e.Undo(), t => t.Undo()), Keys.Control | Keys.Z),
            Item("&Redo", () => EditCommand(e => e.Redo(), _ => { }), Keys.Control | Keys.Y),
            new ToolStripSeparator(),
            Item("Cu&t", () => EditCommand(e => e.Cut(), t => t.Cut()), Keys.Control | Keys.X),
            Item("&Copy", () => EditCommand(e => e.Copy(), t => t.Copy()), Keys.Control | Keys.C),
            Item("&Paste", () => EditCommand(e => e.Paste(), t => t.Paste()), Keys.Control | Keys.V),
            Item("Select &All", () => EditCommand(e => e.SelectAll(), t => t.SelectAll()), Keys.Control | Keys.A),
            new ToolStripSeparator(),
            Item("&Find…", Find, Keys.Control | Keys.F),
            Item("Find &Next", FindNext, Keys.F3),
            Item("&Go to Line…", GoToLine, Keys.Control | Keys.L),
            Item("Toggle C&omment", () => ActiveEditor?.ToggleComment(), Keys.Control | Keys.OemQuestion, keyDisplay: "Ctrl+/"),
        });

        // project menu
        var project = new ToolStripMenuItem("&Project");
        project.DropDownItems.AddRange(new ToolStripItem[]
        {
            Item("&Build Project", () => _ = BuildAsync(false), Keys.Control | Keys.B, build: true),
            Item("&Rebuild Project", () => _ = BuildAsync(true), build: true),
            Item("&Clean", () => _ = CleanAsync(), build: true),
            new ToolStripSeparator(),
            Item("References && &Usings…", () => ShowProjectProperties(ProjectPropertiesForm.ReferencesTab), needsProject: true),
            Item("Show in File E&xplorer", () => OpenFolder(_project!.ProjectDirectory), needsProject: true),
            new ToolStripSeparator(),
            Item("&Properties…", () => ShowProjectProperties(ProjectPropertiesForm.GeneralTab), Keys.Alt | Keys.Enter, needsProject: true),
        });

        // run menu
        var run = new ToolStripMenuItem("&Run");
        run.DropDownItems.Add(Item("&Run", () => _ = RunProjectAsync(), Keys.Control | Keys.F11, build: true));

        // window menu
        var window = new ToolStripMenuItem("&Window");
        window.DropDownItems.AddRange(new ToolStripItem[] { Item("&Preferences…", ShowPreferences), Item("&Reset Layout", ResetLayout) });

        // help menu
        var help = new ToolStripMenuItem("&Help");
        help.DropDownItems.Add(Item("&About OpenBench", () => ShowMessage(
            $"OpenBench {HostVersion}\nDeveloped by E- H.v.G\nA bare-bones C# workbench.\nPlugins folder: {PluginManager.PluginsDirectory}", "About OpenBench")));

        _menu.Items.AddRange(new ToolStripItem[] { file, edit, project, run, _pluginsMenu, window, help });
    }

    // toolbar
    private void BuildToolbar()
    {
        ToolStripButton Btn(string text, string tip, Action onClick, bool build = false)
        {
            var b = new ToolStripButton(text, null, (_, _) => onClick()) { DisplayStyle = ToolStripItemDisplayStyle.Text, ToolTipText = tip };
            if (build) _buildCommands.Add(b);
            return b;
        }

        _toolbar.Items.AddRange(new ToolStripItem[]
        {
            Btn("New Project", "New project (Ctrl+Shift+N)", NewProject),
            Btn("Open", "Open project (Ctrl+Shift+O)", OpenProjectDialog),
            Btn("Save", "Save (Ctrl+S)", SaveActive),
            Btn("Save All", "Save all (Ctrl+Shift+S)", SaveAll),
            new ToolStripSeparator(),
            Btn("▶ Build", "Build (Ctrl+B)", () => _ = BuildAsync(false), build: true),
            Btn("▶ Run", "Build and run (Ctrl+F11)", () => _ = RunProjectAsync(), build: true),
            new ToolStripSeparator(),
            new ToolStripLabel("Target:"), _tfCombo,
            new ToolStripLabel("C#:"), _langCombo,
        });

        _tfCombo.SelectedIndexChanged += (_, _) => { if (_tfCombo.SelectedItem is string tf) UpdateProject(p => p.TargetFramework = tf); };
        _langCombo.SelectedIndexChanged += (_, _) => { if (_langCombo.SelectedItem is string lang) UpdateProject(p => p.LangVersion = lang); };
    }

    private void UpdateProject(Action<BenchProject> change)
    {
        if (_updatingCombos || _project is null) return;
        change(_project);
        _project.Save();
        RefreshExplorer();
    }

    // layout
    private void BuildLayout()
    {
        _leftSplit.Panel1.Controls.Add(CreateView("Package Explorer", _explorer));
        _leftSplit.Panel2.Controls.Add(_rightSplit);
        _rightSplit.Panel1.Controls.Add(_editorTabs);
        _rightSplit.Panel2.Controls.Add(CreateView("Outline", _outline));
        _outerSplit.Panel1.Controls.Add(_leftSplit);
        _outerSplit.Panel2.Controls.Add(_bottomTabs);

        foreach (var (col, w) in new[] { ("Severity", 70), ("Code", 80), ("Description", 560), ("File", 180), ("Line", 60) }) _problems.Columns.Add(col, w);
        _problemsPage.Controls.Add(_problems);
        _consolePage.Controls.Add(_console);
        _bottomTabs.TabPages.AddRange(new[] { _problemsPage, _consolePage });

        // explorer
        _explorer.NodeMouseDoubleClick += (_, e) => OpenNode(e.Node);
        _explorer.NodeMouseClick += (_, e) => { if (e.Button == MouseButtons.Right) _explorer.SelectedNode = e.Node; };
        _explorer.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter) OpenNode(_explorer.SelectedNode);
            if (e.KeyCode == Keys.Delete) RemoveSelectedNode();
        };
        _explorer.ContextMenuStrip = BuildExplorerMenu();

        // outline
        _outline.NodeMouseDoubleClick += (_, e) => { if (e.Node.Tag is int line) ActiveEditor?.GoTo(line, 1); };

        // problems
        _problems.DoubleClick += (_, _) =>
        {
            if (_problems.SelectedItems.Count > 0 && _problems.SelectedItems[0].Tag is BuildDiagnostic d && File.Exists(d.File) && d.File.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
                OpenEditor(d.File)?.GoTo(d.Line, d.Column);
        };

        // editor tabs (middle click closes)
        _editorTabs.SelectedIndexChanged += (_, _) => OnActiveEditorChanged();
        _editorTabs.MouseUp += (_, e) =>
        {
            if (e.Button != MouseButtons.Middle) return;
            var i = Enumerable.Range(0, _editorTabs.TabCount).FirstOrDefault(t => _editorTabs.GetTabRect(t).Contains(e.Location), -1);
            if (i >= 0) CloseEditor(_editorTabs.TabPages[i]);
        };
    }

    private static Control CreateView(string title, Control content)
    {
        var header = new Label
        {
            Text = "  " + title, Dock = DockStyle.Top, Height = 24, TextAlign = ContentAlignment.MiddleLeft,
            BackColor = Color.FromArgb(222, 228, 240), Font = new Font(SystemFonts.MessageBoxFont ?? DefaultFont, FontStyle.Bold),
        };
        var panel = new Panel { Dock = DockStyle.Fill, BorderStyle = BorderStyle.FixedSingle, BackColor = Color.White };
        panel.Controls.AddRange(new[] { content, header });
        return panel;
    }

    // explorer context menu
    private ContextMenuStrip BuildExplorerMenu()
    {
        var menu = new ContextMenuStrip();
        var open = new ToolStripMenuItem("Open", null, (_, _) => OpenNode(_explorer.SelectedNode));
        var remove = new ToolStripMenuItem("Remove from Project", null, (_, _) => RemoveSelectedNode());
        menu.Items.AddRange(new ToolStripItem[]
        {
            open,
            new ToolStripSeparator(),
            new ToolStripMenuItem("New C# File…", null, (_, _) => NewFile()),
            new ToolStripMenuItem("Add Existing File…", null, (_, _) => AddExistingFiles()),
            new ToolStripMenuItem("Edit References && Usings…", null, (_, _) => ShowProjectProperties(ProjectPropertiesForm.ReferencesTab)),
            new ToolStripSeparator(),
            remove,
            new ToolStripMenuItem("Show in File Explorer", null, (_, _) =>
            {
                if (_explorer.SelectedNode?.Tag is NodeTag { Path: { } p }) OpenFolder(File.Exists(p) ? Path.GetDirectoryName(p)! : p);
                else if (_project != null) OpenFolder(_project.ProjectDirectory);
            }),
            new ToolStripSeparator(),
            new ToolStripMenuItem("Properties…", null, (_, _) => ShowProjectProperties(ProjectPropertiesForm.GeneralTab)),
        });
        menu.Opening += (_, e) =>
        {
            var kind = (_explorer.SelectedNode?.Tag as NodeTag)?.Kind;
            e.Cancel = _project is null;
            open.Enabled = kind == NodeKind.File;
            remove.Enabled = kind is NodeKind.File or NodeKind.Reference or NodeKind.Using;
        };
        return menu;
    }

    private void ResetLayout()
    {
        try
        {
            _outerSplit.SplitterDistance = Math.Max(200, _outerSplit.Height - 220);
            _leftSplit.SplitterDistance = 250;
            _rightSplit.SplitterDistance = Math.Max(200, _rightSplit.Width - 230);
        }
        catch (InvalidOperationException) { }
    }

    // ---- startup / shutdown ----
    private void OnLoad(object? sender, EventArgs e)
    {
        _plugins.LoadAll(this);
        BuildPluginsMenu();
        AppendConsole($"OpenBench {HostVersion}. {_plugins.Plugins.Count(p => p.Error is null)} plugin(s) loaded from {PluginManager.PluginsDirectory}.");
        foreach (var failed in _plugins.Plugins.Where(p => p.Error != null)) AppendConsole($"Plugin failed to load: {failed.DllPath}: {failed.Error}");
        RebuildRecentMenu();
        UpdateSdkStatus();
        if (!string.IsNullOrEmpty(_startupPath)) OpenPath(_startupPath);
    }

    private void OnFormClosing(object? sender, FormClosingEventArgs e)
    {
        if (!ConfirmSaveAll()) { e.Cancel = true; return; }
        _plugins.ShutdownAll();
        _settings.Save();
    }

    private void OpenPath(string path)
    {
        if (path.EndsWith(BenchProject.Extension, StringComparison.OrdinalIgnoreCase)) OpenProject(path);
        else if (File.Exists(path)) OpenEditor(path);
    }

    // ---- projects ----
    private void NewProject()
    {
        using var d = new NewProjectForm(_settings, SdkLocator.FindSdks(_settings.SdkFolder));
        if (d.ShowDialog(this) == DialogResult.OK && d.Created != null) OpenProject(d.Created.FilePath);
    }

    private void OpenProjectDialog()
    {
        using var d = new OpenFileDialog { Filter = "OpenBench projects (*.obproj)|*.obproj", InitialDirectory = Directory.Exists(_settings.ProjectsFolder) ? _settings.ProjectsFolder : "" };
        if (d.ShowDialog(this) == DialogResult.OK) OpenProject(d.FileName);
    }

    private void OpenProject(string path)
    {
        if (!CloseProject()) return;
        try { _project = BenchProject.Load(path); }
        catch (Exception ex)
        {
            ShowMessage($"Could not open {path}:\n{ex.Message}");
            _settings.RecentProjects.RemoveAll(p => string.Equals(p, path, StringComparison.OrdinalIgnoreCase));
            RebuildRecentMenu();
            return;
        }

        _settings.AddRecent(_project.FilePath);
        RebuildRecentMenu();
        RefreshExplorer();
        UpdateProjectState();
        _statusText.Text = "Opened " + _project.FilePath;
        var first = _project.Files.FirstOrDefault(f => Path.GetFileName(f).Equals("Program.cs", StringComparison.OrdinalIgnoreCase)) ?? _project.Files.FirstOrDefault();
        if (first != null && File.Exists(_project.GetAbsolutePath(first))) OpenEditor(_project.GetAbsolutePath(first));
    }

    private bool CloseProject()
    {
        if (!ConfirmSaveAll()) return false;
        foreach (var page in _editorTabs.TabPages.Cast<TabPage>().ToList()) { _editorTabs.TabPages.Remove(page); page.Dispose(); }
        _project = null;
        RefreshExplorer();
        OnActiveEditorChanged();
        UpdateProjectState();
        return true;
    }

    private void ShowProjectProperties(int tab)
    {
        if (_project is null) return;
        using var d = new ProjectPropertiesForm(_project, SdkLocator.FindSdks(_settings.SdkFolder), tab);
        if (d.ShowDialog(this) != DialogResult.OK) return;
        _project.Save();
        RefreshExplorer();
        UpdateProjectState();
    }

    private void NewFile()
    {
        if (_project is null) return;
        var folder = _explorer.SelectedNode?.Tag switch
        {
            NodeTag { Kind: NodeKind.Folder, Path: { } dir } => dir,
            NodeTag { Kind: NodeKind.File, Path: { } f } => Path.GetDirectoryName(f)!,
            _ => _project.ProjectDirectory,
        };

        var name = PromptForm.Ask(this, "New C# File", @"File name (can include a subfolder, e.g. Models\Customer.cs):", "Class1.cs");
        if (string.IsNullOrWhiteSpace(name)) return;
        var path = Path.GetFullPath(Path.Combine(folder, Path.HasExtension(name) ? name : name + ".cs"));
        if (File.Exists(path)) { ShowMessage("A file with that name already exists."); return; }

        // namespace = project + subfolders
        var relDir = Path.GetRelativePath(_project.ProjectDirectory, Path.GetDirectoryName(path)!);
        var ns = _project.SafeName + (relDir == "." || relDir.StartsWith("..", StringComparison.Ordinal) ? ""
            : "." + string.Join(".", relDir.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).Select(BenchProject.MakeIdentifier)));

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, Templates.NewClass(ns, BenchProject.MakeIdentifier(Path.GetFileNameWithoutExtension(path))).Replace("\r\n", "\n").Replace("\n", "\r\n"));
        _project.AddFile(path);
        _project.Save();
        RefreshExplorer();
        OpenEditor(path);
    }

    private void AddExistingFiles()
    {
        if (_project is null) return;
        using var d = new OpenFileDialog { Filter = "C# files (*.cs)|*.cs|All files (*.*)|*.*", Multiselect = true, InitialDirectory = _project.ProjectDirectory };
        if (d.ShowDialog(this) != DialogResult.OK) return;
        foreach (var f in d.FileNames) _project.AddFile(f);
        _project.Save();
        RefreshExplorer();
    }

    private void OpenNode(TreeNode? node)
    {
        if (node?.Tag is NodeTag { Kind: NodeKind.File, Path: { } path }) OpenEditor(path);
    }

    private void RemoveSelectedNode()
    {
        if (_project is null || _explorer.SelectedNode?.Tag is not NodeTag tag) return;
        switch (tag)
        {
            case { Kind: NodeKind.File, Path: { } path }:
                if (MessageBox.Show(this, $"Remove {Path.GetFileName(path)} from the project?\n(The file stays on disk.)", "OpenBench", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;
                _project.RemoveFile(path);
                break;
            case { Kind: NodeKind.Reference, Data: BenchReference r }: _project.References.Remove(r); break;
            case { Kind: NodeKind.Using, Data: string u }: _project.GlobalUsings.Remove(u); break;
            default: return;
        }

        _project.Save();
        RefreshExplorer();
    }

    // package explorer tree
    private void RefreshExplorer()
    {
        _explorer.BeginUpdate();
        _explorer.Nodes.Clear();
        if (_project != null)
        {
            var root = new TreeNode($"{_project.Name}   [{ProjectBuilder.EffectiveTargetFramework(_project)}, C# {_project.LangVersion}]")
            {
                Tag = new NodeTag(NodeKind.Project, _project.ProjectDirectory),
                NodeFont = new Font(_explorer.Font, FontStyle.Bold),
            };

            var folders = new Dictionary<string, TreeNode>(StringComparer.OrdinalIgnoreCase);
            foreach (var rel in _project.Files.OrderBy(f => !f.Contains('\\') && !f.Contains('/')).ThenBy(f => f, StringComparer.OrdinalIgnoreCase))
            {
                var parts = rel.Split('\\', '/');
                var parent = root;
                for (var i = 0; i < parts.Length - 1; i++)
                {
                    var key = string.Join("\\", parts[..(i + 1)]);
                    if (!folders.TryGetValue(key, out var node))
                    {
                        parent.Nodes.Add(node = new TreeNode(parts[i]) { Tag = new NodeTag(NodeKind.Folder, _project.GetAbsolutePath(key)) });
                        folders[key] = node;
                    }

                    parent = node;
                }

                var abs = _project.GetAbsolutePath(rel);
                parent.Nodes.Add(new TreeNode(parts[^1]) { Tag = new NodeTag(NodeKind.File, abs), ToolTipText = abs, ForeColor = File.Exists(abs) ? SystemColors.WindowText : Color.Red });
            }

            var refs = new TreeNode($"References ({_project.References.Count})") { Tag = new NodeTag(NodeKind.References) };
            refs.Nodes.AddRange(_project.References.Select(r => new TreeNode(r.Display) { Tag = new NodeTag(NodeKind.Reference, null, r), ToolTipText = $"{r.Kind}: {(r.Path.Length > 0 ? r.Path : r.Name)}" }).ToArray());
            var usings = new TreeNode($"Global usings ({_project.GlobalUsings.Count})") { Tag = new NodeTag(NodeKind.Usings) };
            usings.Nodes.AddRange(_project.GlobalUsings.Select(u => new TreeNode($"using {u};") { Tag = new NodeTag(NodeKind.Using, null, u) }).ToArray());

            root.Nodes.AddRange(new[] { refs, usings });
            _explorer.Nodes.Add(root);
            root.Expand();
            foreach (var node in folders.Values) node.Expand();
        }

        _explorer.EndUpdate();
    }

    private void UpdateProjectState()
    {
        Text = _project is null ? "OpenBench" : $"{_project.Name} - OpenBench";
        foreach (var item in _needsProject) item.Enabled = _project != null;
        foreach (var item in _buildCommands) item.Enabled = _project != null && !_building;
        PopulateCombos();
    }

    // toolbar combos
    private void PopulateCombos()
    {
        _updatingCombos = true;
        try
        {
            _tfCombo.Items.Clear();
            _langCombo.Items.Clear();
            _tfCombo.Enabled = _langCombo.Enabled = _project != null;
            if (_project is null) return;
            Fill(_tfCombo, SdkLocator.TargetFrameworks(SdkLocator.FindSdks(_settings.SdkFolder)), _project.TargetFramework);
            Fill(_langCombo, SdkLocator.LangVersions, _project.LangVersion);
        }
        finally { _updatingCombos = false; }

        static void Fill(ToolStripComboBox combo, IEnumerable<string> items, string current)
        {
            combo.Items.AddRange(items.Cast<object>().ToArray());
            if (!combo.Items.Contains(current)) combo.Items.Add(current);
            combo.SelectedItem = current;
        }
    }

    private void RebuildRecentMenu()
    {
        _recentMenu.DropDownItems.Clear();
        foreach (var path in _settings.RecentProjects) _recentMenu.DropDownItems.Add(new ToolStripMenuItem(path, null, (_, _) => OpenProject(path)));
        if (_recentMenu.DropDownItems.Count == 0) _recentMenu.DropDownItems.Add(new ToolStripMenuItem("(none)") { Enabled = false });
    }

    // ---- editors ----
    private CodeEditor? ActiveEditor => _editorTabs.SelectedTab?.Tag as CodeEditor;
    private IEnumerable<CodeEditor> Editors => _editorTabs.TabPages.Cast<TabPage>().Select(p => p.Tag).OfType<CodeEditor>();

    private CodeEditor? OpenEditor(string path)
    {
        path = Path.GetFullPath(path);
        var existing = _editorTabs.TabPages.Cast<TabPage>().FirstOrDefault(p => p.Tag is CodeEditor ed && string.Equals(ed.FilePath, path, StringComparison.OrdinalIgnoreCase));
        if (existing != null) { _editorTabs.SelectedTab = existing; return (CodeEditor)existing.Tag!; }
        if (!File.Exists(path)) { ShowMessage($"File not found:\n{path}"); return null; }

        var editor = new CodeEditor(new Font(_settings.EditorFontName, _settings.EditorFontSize)) { Dock = DockStyle.Fill };
        var page = new TabPage(Path.GetFileName(path)) { Tag = editor, ToolTipText = path };
        page.Controls.Add(editor);
        _editorTabs.TabPages.Add(page);
        try { editor.LoadFile(path); }
        catch (Exception ex)
        {
            _editorTabs.TabPages.Remove(page);
            page.Dispose();
            ShowMessage($"Could not open {path}:\n{ex.Message}");
            return null;
        }

        editor.DirtyChanged += (_, _) => page.Text = Path.GetFileName(editor.FilePath) + (editor.IsDirty ? " *" : "");
        editor.CaretMoved += (_, _) => UpdateCaretStatus();
        editor.ContentSettled += (_, _) => { if (editor == ActiveEditor) RefreshOutline(); };
        _editorTabs.SelectedTab = page;
        OnActiveEditorChanged();
        DocumentOpened?.Invoke(this, new DocumentEventArgs(path));
        editor.Box.Focus();
        return editor;
    }

    private void OpenFileDialogCommand()
    {
        using var d = new OpenFileDialog { Filter = "C# files (*.cs)|*.cs|OpenBench projects (*.obproj)|*.obproj|All files (*.*)|*.*", Multiselect = true };
        if (d.ShowDialog(this) == DialogResult.OK) foreach (var f in d.FileNames) OpenPath(f);
    }

    private void SaveEditor(CodeEditor editor)
    {
        try
        {
            editor.Save();
            _statusText.Text = "Saved " + editor.FilePath;
            DocumentSaved?.Invoke(this, new DocumentEventArgs(editor.FilePath));
        }
        catch (Exception ex) { ShowMessage($"Could not save {editor.FilePath}:\n{ex.Message}"); }
    }

    private void SaveActive() { if (ActiveEditor is { } e) SaveEditor(e); }
    private void SaveAll() { foreach (var e in Editors.Where(e => e.IsDirty).ToList()) SaveEditor(e); }
    private void CloseActiveEditor() { if (_editorTabs.SelectedTab is { } page) CloseEditor(page); }

    private bool ConfirmSaveAll()
    {
        var dirty = Editors.Where(e => e.IsDirty).ToList();
        if (dirty.Count == 0) return true;
        var answer = MessageBox.Show(this, "Save changes to the following files?\n\n" + string.Join("\n", dirty.Select(d => Path.GetFileName(d.FilePath))), "OpenBench", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
        if (answer == DialogResult.Yes) dirty.ForEach(SaveEditor);
        return answer != DialogResult.Cancel;
    }

    private void CloseEditor(TabPage page)
    {
        if (page.Tag is CodeEditor { IsDirty: true } editor)
        {
            var answer = MessageBox.Show(this, $"Save changes to {Path.GetFileName(editor.FilePath)}?", "OpenBench", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
            if (answer == DialogResult.Cancel) return;
            if (answer == DialogResult.Yes) SaveEditor(editor);
        }

        _editorTabs.TabPages.Remove(page);
        page.Dispose();
        OnActiveEditorChanged();
    }

    private void OnActiveEditorChanged()
    {
        RefreshOutline();
        UpdateCaretStatus();
        ActiveDocumentChanged?.Invoke(this, new DocumentEventArgs(ActiveEditor?.FilePath ?? ""));
    }

    private void UpdateCaretStatus() =>
        _statusPos.Text = ActiveEditor is { } e ? $"Ln {e.CaretPosition.Line}, Col {e.CaretPosition.Column}" : "";

    // outline tree
    private void RefreshOutline()
    {
        _outline.BeginUpdate();
        _outline.Nodes.Clear();
        if (ActiveEditor is { } editor)
        {
            TreeNode? type = null;
            foreach (var item in OutlineParser.Parse(editor.Box.Text))
            {
                var node = new TreeNode(item.IsType ? $"{item.Kind} {item.Name}" : item.Name) { Tag = item.Line };
                if (item.IsType) { node.NodeFont = new Font(_outline.Font, FontStyle.Bold); _outline.Nodes.Add(type = node); }
                else (type?.Nodes ?? _outline.Nodes).Add(node);
            }

            _outline.ExpandAll();
        }

        _outline.EndUpdate();
    }

    // edit commands go to the editor or the focused textbox
    private void EditCommand(Action<CodeEditor> onEditor, Action<TextBoxBase> onOther)
    {
        var focused = ActiveControl;
        while (focused is ContainerControl { ActiveControl: { } inner }) focused = inner;
        if (ActiveEditor is { } editor && focused == editor.Box) onEditor(editor);
        else if (focused is TextBoxBase box) onOther(box);
    }

    // find / goto
    private void Find()
    {
        if (ActiveEditor is not { } editor) return;
        var sel = editor.Box.SelectedText;
        var text = PromptForm.Ask(this, "Find", "Find what:", sel.Length > 0 && !sel.Contains('\n') ? sel : _lastSearch);
        if (string.IsNullOrEmpty(text)) return;
        _lastSearch = text;
        FindNext();
    }

    private void FindNext()
    {
        if (ActiveEditor is not { } editor) return;
        if (_lastSearch.Length == 0) Find();
        else _statusText.Text = editor.FindNext(_lastSearch) ? "" : $"'{_lastSearch}' not found";
    }

    private void GoToLine()
    {
        if (ActiveEditor is { } editor && int.TryParse(PromptForm.Ask(this, "Go to Line", "Line number:", editor.CaretPosition.Line.ToString()), out var line))
            editor.GoTo(line, 1);
    }

    // ---- build / run ----
    private async Task<bool> BuildAsync(bool rebuild)
    {
        if (_project is null || _building) return false;
        SaveAll();
        BeginBuild("Building " + _project.Name + "…");
        BuildStarted?.Invoke(this, new BuildEventArgs(_project.FilePath, false, 0, 0));

        BuildResult result;
        try { result = await _builder.BuildAsync(_project, _settings, rebuild); }
        catch (Exception ex) { AppendConsole("Build could not start: " + ex.Message); result = new BuildResult(false, new()); }
        finally { EndBuild(); }

        ShowDiagnostics(result.Diagnostics);
        var errors = result.Diagnostics.Count(d => d.IsError);
        var warnings = result.Diagnostics.Count - errors;
        _statusText.Text = result.Success ? $"Build succeeded, {warnings} warning(s)" : $"Build FAILED: {errors} error(s), {warnings} warning(s)";
        if (!result.Success && errors > 0) _bottomTabs.SelectedTab = _problemsPage;
        BuildFinished?.Invoke(this, new BuildEventArgs(_project?.FilePath ?? "", result.Success, errors, warnings));
        return result.Success;
    }

    private async Task CleanAsync()
    {
        if (_project is null || _building) return;
        BeginBuild("Cleaning…");
        try { _statusText.Text = (await _builder.CleanAsync(_project, _settings)).Success ? "Clean finished" : "Clean failed"; }
        catch (Exception ex) { AppendConsole("Clean could not start: " + ex.Message); }
        finally { EndBuild(); }
    }

    private async Task RunProjectAsync()
    {
        if (_project is null) return;
        if (_project.OutputType == "Library") { ShowMessage("This project is a class library, so there is nothing to run.\nChange the output type under Project > Properties."); return; }
        if (!await BuildAsync(false) || _project is null || SdkLocator.FindDotnetExe(_settings.SdkFolder) is not { } dotnet) return;
        try { ProjectBuilder.Launch(dotnet, _project); _statusText.Text = "Started " + _project.Name; }
        catch (Exception ex) { ShowMessage("Could not start the program:\n" + ex.Message); }
    }

    private void BeginBuild(string status)
    {
        _building = true;
        UpdateProjectState();
        _console.Clear();
        _problems.Items.Clear();
        _bottomTabs.SelectedTab = _consolePage;
        _statusText.Text = status;
        Cursor = Cursors.AppStarting;
    }

    private void EndBuild()
    {
        _building = false;
        UpdateProjectState();
        Cursor = Cursors.Default;
    }

    // problems list
    private void ShowDiagnostics(IEnumerable<BuildDiagnostic> diagnostics)
    {
        _problems.BeginUpdate();
        _problems.Items.Clear();
        foreach (var d in diagnostics.OrderByDescending(d => d.IsError).ThenBy(d => d.File).ThenBy(d => d.Line))
        {
            _problems.Items.Add(new ListViewItem(new[] { d.IsError ? "Error" : "Warning", d.Code, d.Message, Path.GetFileName(d.File), d.Line > 0 ? d.Line.ToString() : "" })
            {
                Tag = d, ToolTipText = d.File, ForeColor = d.IsError ? Color.DarkRed : Color.DarkGoldenrod,
            });
        }

        _problems.EndUpdate();
        _problemsPage.Text = _problems.Items.Count == 0 ? "Problems" : $"Problems ({_problems.Items.Count})";
    }

    // console
    private void AppendConsole(string line)
    {
        if (IsDisposed || Disposing) return;
        if (!InvokeRequired) _console.AppendText(line + Environment.NewLine);
        else if (IsHandleCreated) BeginInvoke(new Action<string>(AppendConsole), line);
    }

    // ---- preferences / plugins ----
    private void ShowPreferences()
    {
        using var d = new PreferencesForm(_settings);
        if (d.ShowDialog(this) != DialogResult.OK) return;
        _settings.Save();
        UpdateSdkStatus();
        UpdateProjectState();
        foreach (var editor in Editors) editor.ApplyFont(new Font(_settings.EditorFontName, _settings.EditorFontSize));
    }

    private void UpdateSdkStatus()
    {
        var sdks = SdkLocator.FindSdks(_settings.SdkFolder);
        var ok = sdks.Count > 0 && SdkLocator.FindDotnetExe(_settings.SdkFolder) != null;
        var def = string.IsNullOrEmpty(_settings.DefaultSdkVersion) && ok ? sdks[^1].VersionText + " (newest)" : _settings.DefaultSdkVersion;
        _statusSdk.Text = ok ? $"{sdks.Count} SDK(s) found, default {def}" : "No .NET SDK found. Set the folder in Window > Preferences";
        _statusSdk.ForeColor = ok ? SystemColors.ControlText : Color.DarkRed;
    }

    // plugins menu
    private void BuildPluginsMenu()
    {
        _pluginsMenu.DropDownItems.Clear();
        var keys = new KeysConverter();
        foreach (var plugin in _plugins.Plugins.Where(p => p.Instance != null))
        {
            var name = plugin.Instance!.Name;
            var sub = new ToolStripMenuItem(name);
            foreach (var cmd in plugin.Commands)
            {
                if (cmd.IsSeparator) { sub.DropDownItems.Add(new ToolStripSeparator()); continue; }
                var item = new ToolStripMenuItem(cmd.Title, null, (_, _) =>
                {
                    try { cmd.Execute(); }
                    catch (Exception ex) { ShowMessage($"Plugin '{name}' failed:\n{ex.Message}"); }
                });
                if (!string.IsNullOrWhiteSpace(cmd.Shortcut))
                {
                    try { item.ShortcutKeys = (Keys)keys.ConvertFromInvariantString(cmd.Shortcut)!; }
                    catch { AppendConsole($"Plugin '{name}': ignored invalid shortcut '{cmd.Shortcut}'."); }
                }

                sub.DropDownItems.Add(item);
            }

            _pluginsMenu.DropDownItems.Add(sub);
        }

        if (_pluginsMenu.DropDownItems.Count > 0) _pluginsMenu.DropDownItems.Add(new ToolStripSeparator());
        _pluginsMenu.DropDownItems.AddRange(new ToolStripItem[]
        {
            Item("Plugin &Manager…", () => { using var d = new PluginManagerForm(_plugins); d.ShowDialog(this); }),
            Item("Open Plugins &Folder", () => OpenFolder(PluginManager.PluginsDirectory)),
            Item("Open Plugin &Config Folder", () => OpenFolder(PluginConfigDirectory)),
        });
    }

    public static void OpenFolder(string path)
    {
        Directory.CreateDirectory(path);
        Process.Start(new ProcessStartInfo("explorer.exe", $"\"{path}\"") { UseShellExecute = true });
    }

    // tree node tags
    private enum NodeKind { Project, Folder, File, References, Reference, Usings, Using }
    private sealed record NodeTag(NodeKind Kind, string? Path = null, object? Data = null);
}
