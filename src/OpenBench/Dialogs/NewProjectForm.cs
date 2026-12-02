namespace OpenBench.Dialogs;

// new project
public sealed class NewProjectForm : Form
{
    private readonly TextBox _name = new() { Text = "MyApp" }, _location = new();
    private readonly ComboBox _template = new() { DropDownStyle = ComboBoxStyle.DropDownList }, _tf = new(), _lang = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly Label _hint = new() { AutoSize = true, ForeColor = Color.DimGray };

    public NewProjectForm(AppSettings settings, IReadOnlyList<SdkInfo> sdks)
    {
        DialogHelpers.SetupDialog(this, "New C# Project", 520, 270);
        _location.Text = settings.ProjectsFolder;
        _template.Items.AddRange(new object[] { "Console application", "Windows Forms application", "Class library" });
        _template.SelectedIndex = 0;

        var tfs = SdkLocator.TargetFrameworks(sdks).ToArray();
        var newest = sdks.Count > 0 ? $"net{sdks[^1].Major}.0" : "net8.0";
        _tf.Items.AddRange(tfs);
        _tf.Text = tfs.Contains(newest) ? newest : "net8.0";
        _lang.Items.AddRange(SdkLocator.LangVersions);
        _lang.SelectedItem = "default";
        _tf.TextChanged += (_, _) => UpdateHint();
        UpdateHint();

        var grid = DialogHelpers.Grid();
        DialogHelpers.AddRow(grid, "Project name:", _name);
        DialogHelpers.AddRow(grid, "Location:", DialogHelpers.WithButton(_location, "Browse…", Browse));
        DialogHelpers.AddRow(grid, "Template:", _template);
        DialogHelpers.AddRow(grid, "Target framework:", _tf);
        DialogHelpers.AddRow(grid, "C# version:", _lang);
        DialogHelpers.AddRow(grid, "", _hint);
        Controls.AddRange(new Control[] { grid, DialogHelpers.OkCancel(this, "Create") });

        FormClosing += (_, e) =>
        {
            if (DialogResult != DialogResult.OK || TryCreate(out var error)) return;
            MessageBox.Show(this, error, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            e.Cancel = true;
        };
    }

    public BenchProject? Created { get; private set; }

    private void UpdateHint() => _hint.Text = $"\"default\" means C# {SdkLocator.DefaultLangVersionFor(_tf.Text)} for {_tf.Text}.";

    private void Browse()
    {
        using var d = new FolderBrowserDialog { SelectedPath = _location.Text, UseDescriptionForTitle = true, Description = "Where should the project folder be created?" };
        if (d.ShowDialog(this) == DialogResult.OK) _location.Text = d.SelectedPath;
    }

    // create files
    private bool TryCreate(out string error)
    {
        error = "";
        var name = _name.Text.Trim();
        if (name.Length == 0 || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) { error = "Enter a valid project name."; return false; }

        var dir = Path.Combine(_location.Text.Trim(), name);
        var file = Path.Combine(dir, name + BenchProject.Extension);
        if (File.Exists(file)) { error = $"A project already exists at {file}."; return false; }

        try
        {
            Directory.CreateDirectory(dir);
            var ns = BenchProject.MakeIdentifier(name);
            var p = new BenchProject { Name = name, TargetFramework = _tf.Text.Trim(), LangVersion = (string)_lang.SelectedItem!, FilePath = file, GlobalUsings = Templates.DefaultGlobalUsings.ToList() };
            var (output, source, code) = _template.SelectedIndex switch
            {
                1 => ("WinExe", "Program.cs", Templates.WinFormsProgram(ns)),
                2 => ("Library", "Class1.cs", Templates.NewClass(ns, "Class1")),
                _ => ("Exe", "Program.cs", Templates.ConsoleProgram(ns)),
            };
            p.OutputType = output;
            if (output == "WinExe") { p.UseWindowsForms = true; p.GlobalUsings.Add("System.Drawing"); }
            File.WriteAllText(Path.Combine(dir, source), code.Replace("\r\n", "\n").Replace("\n", "\r\n"));
            p.Files.Add(source);
            p.Save();
            Created = p;
            return true;
        }
        catch (Exception ex) { error = ex.Message; return false; }
    }
}
