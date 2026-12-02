namespace OpenBench.Dialogs;

// preferences
public sealed class PreferencesForm : Form
{
    private const string NewestSdk = "(newest installed)";
    private readonly AppSettings _settings;
    private readonly TextBox _sdkFolder = new(), _projectsFolder = new();
    private readonly ListBox _found = new() { Height = 110, IntegralHeight = false };
    private readonly Label _dotnet = new() { AutoSize = true, ForeColor = Color.DimGray };
    private readonly ComboBox _defaultSdk = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly NumericUpDown _fontSize = new() { Minimum = 6, Maximum = 32, DecimalPlaces = 1, Increment = 0.5m };

    public PreferencesForm(AppSettings settings)
    {
        _settings = settings;
        DialogHelpers.SetupDialog(this, "Preferences", 620, 380);
        _sdkFolder.Text = settings.SdkFolder;
        _sdkFolder.TextChanged += (_, _) => Rescan();
        _projectsFolder.Text = settings.ProjectsFolder;
        _fontSize.Value = (decimal)Math.Clamp(settings.EditorFontSize, 6f, 32f);

        var grid = DialogHelpers.Grid();
        DialogHelpers.AddRow(grid, ".NET SDK folder:", DialogHelpers.WithButton(_sdkFolder, "Browse…", () => BrowseInto(_sdkFolder, @"Folder with the SDK versions, e.g. C:\Program Files\dotnet\sdk")));
        DialogHelpers.AddRow(grid, "SDKs found:", _found);
        DialogHelpers.AddRow(grid, "dotnet:", _dotnet);
        DialogHelpers.AddRow(grid, "Default SDK:", _defaultSdk);
        DialogHelpers.AddRow(grid, "Projects folder:", DialogHelpers.WithButton(_projectsFolder, "Browse…", () => BrowseInto(_projectsFolder, "Default location for new projects")));
        DialogHelpers.AddRow(grid, "Editor font size:", _fontSize);
        Controls.AddRange(new Control[] { grid, DialogHelpers.OkCancel(this) });
        Rescan();

        FormClosing += (_, _) =>
        {
            if (DialogResult != DialogResult.OK) return;
            var sdk = (string?)_defaultSdk.SelectedItem ?? NewestSdk;
            _settings.SdkFolder = _sdkFolder.Text.Trim();
            _settings.DefaultSdkVersion = sdk == NewestSdk ? "" : sdk;
            _settings.ProjectsFolder = _projectsFolder.Text.Trim();
            _settings.EditorFontSize = (float)_fontSize.Value;
        };
    }

    // sdk scan
    private void Rescan()
    {
        var folder = _sdkFolder.Text.Trim();
        var sdks = SdkLocator.FindSdks(folder).Reverse().ToList();
        _found.Items.Clear();
        _found.Items.AddRange(sdks.Count == 0 ? new object[] { "No SDKs found in this folder." } : sdks.Select(s => (object)$"{s.VersionText}    ({s.Folder})").ToArray());
        _dotnet.Text = SdkLocator.FindDotnetExe(folder) ?? "dotnet.exe not found (it should be in the parent of the SDK folder)";

        var current = (string?)_defaultSdk.SelectedItem ?? _settings.DefaultSdkVersion;
        _defaultSdk.Items.Clear();
        _defaultSdk.Items.Add(NewestSdk);
        _defaultSdk.Items.AddRange(sdks.Select(s => (object)s.VersionText).ToArray());
        _defaultSdk.SelectedItem = _defaultSdk.Items.Contains(current) ? current : NewestSdk;
    }

    private void BrowseInto(TextBox box, string description)
    {
        using var d = new FolderBrowserDialog { SelectedPath = box.Text, Description = description, UseDescriptionForTitle = true };
        if (d.ShowDialog(this) == DialogResult.OK) box.Text = d.SelectedPath;
    }
}
