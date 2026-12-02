namespace OpenBench;

// splash
public sealed class SplashForm : Form
{
    private static readonly Color Back = Color.FromArgb(43, 76, 126), Accent = Color.FromArgb(230, 120, 40);

    private readonly System.Windows.Forms.Timer _timer = new();

    public SplashForm(int duration)
    {
        _timer.Interval = duration;
        _timer.Tick += (_, _) => { _timer.Stop(); Close(); };
        Shown += (_, _) => _timer.Start();
        Click += (_, _) => Close();
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.CenterScreen;
        ShowInTaskbar = false;
        TopMost = true;
        ClientSize = new Size(660, 260);
        BackColor = Back;
        DoubleBuffered = true;
        Icon = MainForm.AppIcon;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        using (var icon = new Icon(MainForm.AppIcon, 128, 128)) g.DrawIcon(icon, new Rectangle(28, 56, 96, 96));
        using var title = new Font("Segoe UI", 30f, FontStyle.Bold);
        using var small = new Font("Segoe UI", 10f);
        using var accent = new SolidBrush(Accent);
        TextRenderer.DrawText(g, "OpenBench By E-H.v.G", title, new Point(140, 62), Color.White);
        TextRenderer.DrawText(g, "A bare-bones C# workbench", small, new Point(146, 120), Color.Gainsboro);
        TextRenderer.DrawText(g, "Version " + Application.ProductVersion.Split('+')[0], small, new Point(146, 142), Color.Gainsboro);
        TextRenderer.DrawText(g, "Developed by E- H.v.G", small, new Point(16, 228), Color.Gainsboro);
        TextRenderer.DrawText(g, "Loading…", small, new Point(ClientSize.Width - 80, 228), Color.White);
        g.FillRectangle(accent, 0, ClientSize.Height - 6, ClientSize.Width, 6);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _timer.Dispose();
        base.Dispose(disposing);
    }
}
