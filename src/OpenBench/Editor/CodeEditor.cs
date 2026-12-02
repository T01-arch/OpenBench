namespace OpenBench.Editor;

// code editor
public sealed class CodeEditor : UserControl
{
    private const int WM_SETREDRAW = 0x000B, EM_GETSCROLLPOS = 0x04DD, EM_SETSCROLLPOS = 0x04DE, MaxHighlightLength = 400_000;
    private const string Indent = "    ";

    // eclipse colours
    private static readonly Color TextColor = Color.Black, KeywordColor = Color.FromArgb(0x7F, 0x00, 0x55), StringColor = Color.FromArgb(0x2A, 0x00, 0xFF),
        CommentColor = Color.FromArgb(0x3F, 0x7F, 0x5F), DocColor = Color.FromArgb(0x3F, 0x5F, 0xBF), PreprocessorColor = Color.FromArgb(0x64, 0x64, 0x64);

    private const string Keywords =
        "abstract|as|base|bool|break|byte|case|catch|char|checked|class|const|continue|decimal|default|delegate|do|double|" +
        "else|enum|event|explicit|extern|false|finally|fixed|float|for|foreach|goto|if|implicit|in|int|interface|internal|is|" +
        "lock|long|namespace|new|null|object|operator|out|override|params|private|protected|public|readonly|ref|return|sbyte|" +
        "sealed|short|sizeof|stackalloc|static|string|struct|switch|this|throw|true|try|typeof|uint|ulong|unchecked|unsafe|" +
        "ushort|using|virtual|void|volatile|while|var|async|await|record|init|required|get|set|value|yield|partial|where|" +
        "nameof|dynamic|global|when|with|not|and|or|file|scoped|nint|nuint";

    // tokenizer
    private static readonly Regex Tokens = new(
        @"(?<doc>///[^\n]*)|(?<comment>//[^\n]*|/\*[\s\S]*?(?:\*/|\z))" +
        @"|(?<str>(?:\$@|@\$|@)""(?:[^""]|"""")*""|\$?""(?:\\.|[^""\\\n])*""|'(?:\\.|[^'\\\n])+')" +
        @"|(?<pre>^[ \t]*\#[a-z]+)|(?<kw>\b(?:" + Keywords + @")\b)",
        RegexOptions.Multiline | RegexOptions.Compiled);

    private readonly GutterPanel _gutter;
    private readonly System.Windows.Forms.Timer _settleTimer = new() { Interval = 350 };
    private readonly Stack<(string Text, int Caret)> _undo = new(), _redo = new();
    private Font _bold;
    private bool _internalChange, _dirty, _pendingEdit;
    private string _snapshot = "";
    private int _snapshotCaret;

    public CodeEditor(Font font)
    {
        Box = new RichTextBox
        {
            Dock = DockStyle.Fill, BorderStyle = BorderStyle.None, WordWrap = false, AcceptsTab = true, DetectUrls = false,
            ScrollBars = RichTextBoxScrollBars.Both, HideSelection = false, Font = font, BackColor = Color.White, ForeColor = TextColor,
        };
        _bold = new Font(font, FontStyle.Bold);
        _gutter = new GutterPanel(Box);
        Controls.Add(Box);
        Controls.Add(_gutter);

        Box.TextChanged += OnTextChanged;
        Box.SelectionChanged += (_, _) => { if (!_internalChange) CaretMoved?.Invoke(this, EventArgs.Empty); };
        Box.VScroll += (_, _) => _gutter.Invalidate();
        Box.Resize += (_, _) => _gutter.Invalidate();
        Box.KeyDown += OnKeyDown;
        _settleTimer.Tick += (_, _) => { _settleTimer.Stop(); CommitSnapshot(); Highlight(); ContentSettled?.Invoke(this, EventArgs.Empty); };
    }

    public event EventHandler? DirtyChanged, CaretMoved, ContentSettled;

    public RichTextBox Box { get; }
    public string FilePath { get; private set; } = "";

    public bool IsDirty
    {
        get => _dirty;
        private set { if (_dirty == value) return; _dirty = value; DirtyChanged?.Invoke(this, EventArgs.Empty); }
    }

    public (int Line, int Column) CaretPosition
    {
        get
        {
            var line = Box.GetLineFromCharIndex(Box.SelectionStart);
            return (line + 1, Box.SelectionStart - Box.GetFirstCharIndexFromLine(line) + 1);
        }
    }

    // file
    public void LoadFile(string path)
    {
        FilePath = Path.GetFullPath(path);
        SetTextCore(File.ReadAllText(FilePath).Replace("\r\n", "\n"));
        _undo.Clear();
        _redo.Clear();
        _pendingEdit = false;
        (_snapshot, _snapshotCaret) = (Box.Text, 0);
        Highlight();
        IsDirty = false;
    }

    public void Save()
    {
        File.WriteAllText(FilePath, Box.Text.Replace("\r\n", "\n").Replace("\n", "\r\n"), new UTF8Encoding(true));
        IsDirty = false;
    }

    public void ApplyFont(Font font)
    {
        Box.Font = font;
        _bold.Dispose();
        _bold = new Font(font, FontStyle.Bold);
        Highlight();
    }

    // navigation
    public void GoTo(int line, int column)
    {
        if (line < 1) return;
        var index = Box.GetFirstCharIndexFromLine(line - 1);
        index = Math.Min((index < 0 ? Box.TextLength : index) + Math.Max(0, column - 1), Box.TextLength);
        Box.Select(index, 0);
        Box.ScrollToCaret();
        Box.Focus();
    }

    public bool FindNext(string text)
    {
        if (string.IsNullOrEmpty(text)) return false;
        var start = Math.Min(Box.SelectionStart + Box.SelectionLength, Box.TextLength);
        var index = Box.Find(text, start, RichTextBoxFinds.None);
        if (index < 0 && start > 0) index = Box.Find(text, 0, RichTextBoxFinds.None);
        if (index >= 0) Box.ScrollToCaret();
        return index >= 0;
    }

    // edit commands
    public void Undo() => Step(_undo, _redo);
    public void Redo() => Step(_redo, _undo);
    public void Cut() => Box.Cut();
    public void Copy() => Box.Copy();
    public void SelectAll() => Box.SelectAll();
    public void Paste() { if (Clipboard.ContainsText()) ReplaceSelection(Clipboard.GetText()); }
    public void ReplaceSelection(string text) => Box.SelectedText = text.Replace("\r\n", "\n");

    public void SetAllText(string text)
    {
        _settleTimer.Stop();
        CommitSnapshot();
        _undo.Push((Box.Text, Box.SelectionStart));
        _redo.Clear();
        SetTextCore(text.Replace("\r\n", "\n"));
        (_snapshot, _snapshotCaret) = (Box.Text, 0);
        IsDirty = true;
        Highlight();
        ContentSettled?.Invoke(this, EventArgs.Empty);
    }

    // ctrl+/
    public void ToggleComment()
    {
        var lines = Box.Lines;
        if (lines.Length == 0) return;
        var selEnd = Box.SelectionStart + Box.SelectionLength;
        var first = Box.GetLineFromCharIndex(Box.SelectionStart);
        var last = Box.GetLineFromCharIndex(selEnd);
        if (last > first && Box.SelectionLength > 0 && selEnd == Box.GetFirstCharIndexFromLine(last)) last--;
        last = Math.Min(last, lines.Length - 1);

        var target = lines[first..(last + 1)];
        var uncomment = target.Where(l => l.Trim().Length > 0).All(l => l.TrimStart().StartsWith("//"));
        var changed = target.Select(l =>
        {
            if (l.Trim().Length == 0) return l;
            if (!uncomment) return l.Insert(l.Length - l.TrimStart().Length, "// ");
            var i = l.IndexOf("//", StringComparison.Ordinal);
            return l.Remove(i, i + 2 < l.Length && l[i + 2] == ' ' ? 3 : 2);
        });

        var start = Box.GetFirstCharIndexFromLine(first);
        var replacement = string.Join("\n", changed);
        Box.Select(start, Box.GetFirstCharIndexFromLine(last) + lines[last].Length - start);
        Box.SelectedText = replacement;
        Box.Select(start, replacement.Length);
    }

    // keys
    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Tab && e.Modifiers == Keys.None) ReplaceSelection(Indent);
        else if (e.KeyCode == Keys.Enter && e.Modifiers == Keys.None)
        {
            var lineStart = Box.GetFirstCharIndexFromLine(Box.GetLineFromCharIndex(Box.SelectionStart));
            var before = Box.Text.Substring(lineStart, Box.SelectionStart - lineStart);
            var indent = new string(before.TakeWhile(c => c is ' ' or '\t').ToArray());
            ReplaceSelection("\n" + indent + (before.TrimEnd().EndsWith("{") ? Indent : ""));
        }
        else if (e.KeyCode == Keys.Insert && e.Shift && !e.Control) Paste();
        else if (!(e.Control && !e.Alt && e.KeyCode is Keys.E or Keys.R or Keys.J or Keys.L or Keys.D1 or Keys.D2 or Keys.D5)) return;
        e.Handled = e.SuppressKeyPress = true;
    }

    // undo tracking
    private void OnTextChanged(object? sender, EventArgs e)
    {
        if (_internalChange) return;
        if (!_pendingEdit)
        {
            _undo.Push((_snapshot, _snapshotCaret));
            _redo.Clear();
            _pendingEdit = true;
        }

        IsDirty = true;
        _settleTimer.Stop();
        _settleTimer.Start();
        _gutter.Invalidate();
    }

    private void CommitSnapshot()
    {
        if (!_pendingEdit) return;
        (_snapshot, _snapshotCaret, _pendingEdit) = (Box.Text, Box.SelectionStart, false);
    }

    private void Step(Stack<(string Text, int Caret)> from, Stack<(string Text, int Caret)> to)
    {
        _settleTimer.Stop();
        CommitSnapshot();
        if (from.Count == 0) return;
        to.Push((Box.Text, Box.SelectionStart));
        var (text, caret) = from.Pop();
        SetTextCore(text);
        (_snapshot, _snapshotCaret) = (text, caret);
        Box.Select(Math.Min(caret, Box.TextLength), 0);
        Box.ScrollToCaret();
        IsDirty = true;
        Highlight();
        ContentSettled?.Invoke(this, EventArgs.Empty);
    }

    private void SetTextCore(string text)
    {
        _internalChange = true;
        try { Box.Text = text; } finally { _internalChange = false; }
        _gutter.Invalidate();
    }

    // syntax colouring
    private void Highlight()
    {
        if (Box.TextLength > MaxHighlightLength) return;
        var text = Box.Text;
        var (selStart, selLength) = (Box.SelectionStart, Box.SelectionLength);
        var scroll = Point.Empty;

        _internalChange = true;
        SendMessage(Box.Handle, EM_GETSCROLLPOS, IntPtr.Zero, ref scroll);
        SendMessage(Box.Handle, WM_SETREDRAW, IntPtr.Zero, IntPtr.Zero);
        try
        {
            Box.SelectAll();
            Box.SelectionColor = TextColor;
            Box.SelectionFont = Box.Font;
            foreach (Match m in Tokens.Matches(text))
            {
                Box.Select(m.Index, m.Length);
                if (m.Groups["kw"].Success) { Box.SelectionColor = KeywordColor; Box.SelectionFont = _bold; }
                else Box.SelectionColor = m.Groups["doc"].Success ? DocColor : m.Groups["comment"].Success ? CommentColor : m.Groups["str"].Success ? StringColor : PreprocessorColor;
            }

            Box.Select(selStart, selLength);
        }
        finally
        {
            SendMessage(Box.Handle, EM_SETSCROLLPOS, IntPtr.Zero, ref scroll);
            SendMessage(Box.Handle, WM_SETREDRAW, (IntPtr)1, IntPtr.Zero);
            _internalChange = false;
            Box.Invalidate();
            _gutter.Invalidate();
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { _settleTimer.Dispose(); _bold.Dispose(); }
        base.Dispose(disposing);
    }

    [DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);
    [DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, ref Point lParam);

    // line numbers
    private sealed class GutterPanel : Control
    {
        private readonly RichTextBox _box;

        public GutterPanel(RichTextBox box)
        {
            _box = box;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Dock = DockStyle.Left;
            Width = 52;
            BackColor = Color.FromArgb(245, 245, 245);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(BackColor);
            using (var pen = new Pen(Color.FromArgb(220, 220, 220))) g.DrawLine(pen, Width - 1, 0, Width - 1, Height);
            if (!_box.IsHandleCreated) return;

            var font = _box.Font;
            var count = _box.GetLineFromCharIndex(_box.TextLength) + 1;
            var prevY = int.MinValue;
            for (var line = _box.GetLineFromCharIndex(_box.GetCharIndexFromPosition(new Point(1, 1))); line < count; line++)
            {
                var index = _box.GetFirstCharIndexFromLine(line);
                if (index < 0) break;
                var y = _box.GetPositionFromCharIndex(index).Y;
                if (y < prevY || y > Height) break;
                prevY = y;
                TextRenderer.DrawText(g, (line + 1).ToString(), font, new Rectangle(0, y, Width - 8, font.Height), Color.Gray, TextFormatFlags.Right | TextFormatFlags.NoPadding);
            }
        }
    }
}
