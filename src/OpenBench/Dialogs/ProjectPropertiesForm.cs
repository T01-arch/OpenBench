namespace OpenBench.Dialogs;

// project properties
public sealed class ProjectPropertiesForm : Form
{
    public const int GeneralTab = 0, ReferencesTab = 1, UsingsTab = 2;
    private const string NewestSdk = "(use default / newest installed)", NotInstalled = " (not installed)";

    private readonly BenchProject _project;
    private readonly List<BenchReference> _references;
    private readonly TextBox _name = new();
    private readonly ComboBox _outputType = new() { DropDownStyle = ComboBoxStyle.DropDownList }, _tf = new(),
        _lang = new() { DropDownStyle = ComboBoxStyle.DropDownList }, _sdk = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly Label _langHint = new() { AutoSize = true, ForeColor = Color.DimGray };
    private readonly CheckBox _nullable = new() { Text = "Enable nullable reference types", AutoSize = true },
        _unsafe = new() { Text = "Allow unsafe code", AutoSize = true },
        _winForms = new() { Text = "Use Windows Forms (builds as <framework>-windows)", AutoSize = true };
    private readonly ListView _refList = new() { View = View.Details, FullRowSelect = true, Dock = DockStyle.Fill, HideSelection = false };
    private readonly TextBox _usings = new() { Multiline = true, AcceptsReturn = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill, Font = new Font("Consolas", 10f) };

    public ProjectPropertiesForm(BenchProject project, IReadOnlyList<SdkInfo> sdks, int startTab = GeneralTab)
    {
        _project = project;
        _references = project.References.Select(r => new BenchReference { Kind = r.Kind, Name = r.Name, Version = r.Version, Path = r.Path }).ToList();
        DialogHelpers.SetupDialog(this, $"Properties for {project.Name}", 640, 440);

        var tabs = new TabControl { Dock = DockStyle.Fill };
        tabs.TabPages.AddRange(new[] { GeneralTabPage(sdks), ReferencesTabPage(), UsingsTabPage() });
        tabs.SelectedIndex = Math.Clamp(startTab, 0, tabs.TabCount - 1);
        Controls.AddRange(new Control[] { tabs, DialogHelpers.OkCancel(this) });

        FormClosing += (_, e) =>
        {
            if (DialogResult != DialogResult.OK) return;
            if (_name.Text.Trim().Length > 0 && _tf.Text.Trim().Length > 0) { Apply(); return; }
            MessageBox.Show(this, "Name and target framework are required.", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            e.Cancel = true;
        };
    }

    // general tab
    private TabPage GeneralTabPage(IReadOnlyList<SdkInfo> sdks)
    {
        _name.Text = _project.Name;
        _outputType.Items.AddRange(SdkLocator.OutputTypes);
        _outputType.SelectedItem = _project.OutputType;
        if (_outputType.SelectedIndex < 0) _outputType.SelectedIndex = 0;

        _tf.Items.AddRange(SdkLocator.TargetFrameworks(sdks).ToArray());
        _tf.Text = _project.TargetFramework;
        _tf.TextChanged += (_, _) => UpdateLangHint();

        _lang.Items.AddRange(SdkLocator.LangVersions);
        if (!_lang.Items.Contains(_project.LangVersion)) _lang.Items.Add(_project.LangVersion);
        _lang.SelectedItem = _project.LangVersion;

        _sdk.Items.Add(NewestSdk);
        _sdk.Items.AddRange(sdks.Reverse().Select(s => (object)s.VersionText).ToArray());
        var pinned = _project.SdkVersion;
        if (pinned.Length > 0 && !_sdk.Items.Contains(pinned)) _sdk.Items.Add(pinned += NotInstalled);
        _sdk.SelectedItem = pinned.Length == 0 ? NewestSdk : pinned;

        (_nullable.Checked, _unsafe.Checked, _winForms.Checked) = (_project.Nullable, _project.AllowUnsafe, _project.UseWindowsForms);
        UpdateLangHint();

        var grid = DialogHelpers.Grid();
        DialogHelpers.AddRow(grid, "Name:", _name);
        DialogHelpers.AddRow(grid, "Output type:", _outputType);
        DialogHelpers.AddRow(grid, "Target framework:", _tf);
        DialogHelpers.AddRow(grid, "C# version:", _lang);
        DialogHelpers.AddRow(grid, "", _langHint);
        DialogHelpers.AddRow(grid, ".NET SDK:", _sdk);
        DialogHelpers.AddRow(grid, "", _nullable);
        DialogHelpers.AddRow(grid, "", _unsafe);
        DialogHelpers.AddRow(grid, "", _winForms);
        return Page("General", grid);
    }

    // references tab
    private TabPage ReferencesTabPage()
    {
        _refList.Columns.Add("Kind", 80);
        _refList.Columns.Add("Name", 220);
        _refList.Columns.Add("Version / Path", 280);
        RefreshReferences();
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Right, FlowDirection = FlowDirection.TopDown, Width = 170, Padding = new Padding(6) };
        buttons.Controls.AddRange(new Control[]
        {
            DialogHelpers.MakeButton("Add NuGet package…", AddPackage),
            DialogHelpers.MakeButton("Add assembly (DLL)…", AddAssembly),
            DialogHelpers.MakeButton("Add project…", AddProject),
            DialogHelpers.MakeButton("Remove", RemoveReference),
        });
        return Page("References", _refList, buttons);
    }

    // usings tab
    private TabPage UsingsTabPage()
    {
        _usings.Text = string.Join(Environment.NewLine, _project.GlobalUsings);
        var help = new Label
        {
            Dock = DockStyle.Top, Height = 48, Padding = new Padding(4),
            Text = "One namespace per line. Every file gets these as global usings (C# 10+). Prefix with \"static \" for a static import.",
        };
        return Page("Global usings", _usings, help);
    }

    private static TabPage Page(string title, params Control[] controls)
    {
        var page = new TabPage(title);
        page.Controls.AddRange(controls);
        return page;
    }

    private void UpdateLangHint() => _langHint.Text = $"\"default\" means C# {SdkLocator.DefaultLangVersionFor(_tf.Text.Trim())} for {_tf.Text.Trim()}.";

    private void RefreshReferences()
    {
        _refList.Items.Clear();
        foreach (var r in _references)
            _refList.Items.Add(new ListViewItem(new[] { r.Kind.ToString(), r.Name, r.Kind == ReferenceKind.Package ? r.Version : r.Path }) { Tag = r });
    }

    private void AddReference(BenchReference r)
    {
        _references.Add(r);
        RefreshReferences();
    }

    private void AddPackage()
    {
        var id = PromptForm.Ask(this, "Add NuGet package", "Package id (e.g. Newtonsoft.Json):");
        if (string.IsNullOrWhiteSpace(id)) return;
        var version = PromptForm.Ask(this, "Add NuGet package", "Version (e.g. 13.0.3, or * for latest):", "*");
        if (version != null) AddReference(new BenchReference { Kind = ReferenceKind.Package, Name = id, Version = version.Length == 0 ? "*" : version });
    }

    private void AddAssembly()
    {
        using var d = new OpenFileDialog { Filter = "Assemblies (*.dll)|*.dll", Multiselect = true, InitialDirectory = _project.ProjectDirectory };
        if (d.ShowDialog(this) != DialogResult.OK) return;
        foreach (var f in d.FileNames) AddReference(new BenchReference { Kind = ReferenceKind.Assembly, Name = Path.GetFileNameWithoutExtension(f), Path = f });
    }

    private void AddProject()
    {
        using var d = new OpenFileDialog { Filter = "Projects (*.obproj;*.csproj)|*.obproj;*.csproj", InitialDirectory = Path.GetDirectoryName(_project.ProjectDirectory) ?? _project.ProjectDirectory };
        if (d.ShowDialog(this) != DialogResult.OK) return;
        if (string.Equals(Path.GetFullPath(d.FileName), _project.FilePath, StringComparison.OrdinalIgnoreCase)) { MessageBox.Show(this, "A project cannot reference itself.", Text); return; }
        AddReference(new BenchReference { Kind = ReferenceKind.Project, Name = Path.GetFileNameWithoutExtension(d.FileName), Path = d.FileName });
    }

    private void RemoveReference()
    {
        foreach (ListViewItem item in _refList.SelectedItems) _references.Remove((BenchReference)item.Tag!);
        RefreshReferences();
    }

    // write back
    private void Apply()
    {
        var sdk = (string)_sdk.SelectedItem!;
        _project.Name = _name.Text.Trim();
        _project.OutputType = (string)_outputType.SelectedItem!;
        _project.TargetFramework = _tf.Text.Trim();
        _project.LangVersion = (string)_lang.SelectedItem!;
        _project.SdkVersion = sdk == NewestSdk ? "" : sdk.Replace(NotInstalled, "");
        (_project.Nullable, _project.AllowUnsafe, _project.UseWindowsForms) = (_nullable.Checked, _unsafe.Checked, _winForms.Checked);
        _project.References = _references;
        _project.GlobalUsings = _usings.Lines.Select(l => l.Trim())
            .Select(l => l.StartsWith("global using ", StringComparison.Ordinal) ? l[13..] : l)
            .Select(l => l.StartsWith("using ", StringComparison.Ordinal) ? l[6..] : l)
            .Select(l => l.TrimEnd(';').Trim()).Where(l => l.Length > 0).Distinct().ToList();
    }
}
