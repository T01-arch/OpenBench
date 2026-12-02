namespace OpenBench.Dialogs;

// dialog helpers
internal static class DialogHelpers
{
    public static void SetupDialog(Form form, string title, int width, int height)
    {
        form.Text = title;
        form.FormBorderStyle = FormBorderStyle.FixedDialog;
        form.MaximizeBox = form.MinimizeBox = form.ShowInTaskbar = false;
        form.StartPosition = FormStartPosition.CenterParent;
        form.ClientSize = new Size(width, height);
        form.Font = SystemFonts.MessageBoxFont ?? Control.DefaultFont;
        form.Icon = MainForm.AppIcon;
    }

    public static TableLayoutPanel Grid()
    {
        var grid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Padding = new Padding(10), AutoScroll = true };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        return grid;
    }

    public static void AddRow(TableLayoutPanel grid, string label, Control control)
    {
        var row = grid.RowCount++;
        grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        grid.Controls.Add(new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(3, 6, 8, 3) }, 0, row);
        control.Dock = DockStyle.Fill;
        control.MinimumSize = new Size(0, control.Height);
        grid.Controls.Add(control, 1, row);
    }

    // textbox + button
    public static Panel WithButton(TextBox box, string text, Action onClick)
    {
        var button = new Button { Text = text, Dock = DockStyle.Right, Width = 80 };
        button.Click += (_, _) => onClick();
        box.Dock = DockStyle.Fill;
        var panel = new Panel { Height = box.PreferredHeight + 2 };
        panel.Controls.AddRange(new Control[] { box, button });
        return panel;
    }

    public static Button MakeButton(string text, Action onClick, int width = 150)
    {
        var b = new Button { Text = text, Width = width, Height = 28 };
        b.Click += (_, _) => onClick();
        return b;
    }

    // ok / cancel bar
    public static FlowLayoutPanel OkCancel(Form form, string okText = "OK")
    {
        var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, Width = 90 };
        var ok = new Button { Text = okText, Width = 90 };
        ok.Click += (_, _) => form.DialogResult = DialogResult.OK;
        form.AcceptButton = ok;
        form.CancelButton = cancel;
        var panel = new FlowLayoutPanel { Dock = DockStyle.Bottom, FlowDirection = FlowDirection.RightToLeft, Height = 42, Padding = new Padding(6) };
        panel.Controls.AddRange(new Control[] { cancel, ok });
        return panel;
    }
}
