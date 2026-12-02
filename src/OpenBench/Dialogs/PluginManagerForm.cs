namespace OpenBench.Dialogs;

// plugin manager
public sealed class PluginManagerForm : Form
{
    public PluginManagerForm(PluginManager manager)
    {
        DialogHelpers.SetupDialog(this, "Plugin Manager", 760, 360);
        var list = new ListView { View = View.Details, FullRowSelect = true, Dock = DockStyle.Fill };
        foreach (var (col, w) in new[] { ("Name", 160), ("Version", 70), ("Author", 110), ("Status", 160), ("File", 240) }) list.Columns.Add(col, w);
        var details = new Label { Dock = DockStyle.Bottom, Height = 54, Padding = new Padding(6), ForeColor = Color.DimGray };

        foreach (var p in manager.Plugins)
        {
            var status = p.Error is null ? $"Loaded, {p.Commands.Count(c => !c.IsSeparator)} command(s)" : "Failed";
            list.Items.Add(new ListViewItem(new[] { p.Instance?.Name ?? Path.GetFileNameWithoutExtension(p.DllPath), p.Instance?.Version ?? "", p.Instance?.Author ?? "", status, p.DllPath })
            {
                Tag = p,
                ForeColor = p.Error is null ? SystemColors.WindowText : Color.DarkRed,
            });
        }

        if (manager.Plugins.Count == 0) details.Text = $"No plugins installed. Put each plugin in {PluginManager.PluginsDirectory}\\<Name>\\<Name>.dll and restart OpenBench.";
        list.SelectedIndexChanged += (_, _) =>
        {
            if (list.SelectedItems.Count > 0 && list.SelectedItems[0].Tag is LoadedPlugin p) details.Text = p.Error ?? p.Instance?.Description ?? "";
        };

        var close = new Button { Text = "Close", DialogResult = DialogResult.OK, Width = 90 };
        AcceptButton = CancelButton = close;
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, FlowDirection = FlowDirection.RightToLeft, Height = 42, Padding = new Padding(6) };
        buttons.Controls.AddRange(new Control[] { close, DialogHelpers.MakeButton("Open plugins folder", () => MainForm.OpenFolder(PluginManager.PluginsDirectory)) });
        Controls.AddRange(new Control[] { list, details, buttons });
    }
}
