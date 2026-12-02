namespace OpenBench.Dialogs;

// input box
public sealed class PromptForm : Form
{
    private readonly TextBox _input = new() { Dock = DockStyle.Top };

    private PromptForm(string title, string label, string value)
    {
        DialogHelpers.SetupDialog(this, title, 400, 110);
        Padding = new Padding(12, 10, 12, 0);
        _input.Text = value;
        Controls.AddRange(new Control[] { DialogHelpers.OkCancel(this), _input, new Label { Text = label, Dock = DockStyle.Top, Height = 22 } });
        Shown += (_, _) => { _input.Focus(); _input.SelectAll(); };
    }

    public static string? Ask(IWin32Window owner, string title, string label, string value = "")
    {
        using var f = new PromptForm(title, label, value);
        return f.ShowDialog(owner) == DialogResult.OK ? f._input.Text.Trim() : null;
    }
}
