using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace VideoTrimmer;

/// <summary>
/// The page of the Help window. It draws the Markdown docs/HELP.md uses (headings, paragraphs, lists, two-column tables,
/// bold, code and links) as rich text, so it can be selected, copied and read by a screen reader.
/// </summary>
sealed partial class HelpPage : RichTextBox
{
    /// <summary>A link's place in the text and where it goes.</summary>
    internal readonly record struct Link(int Start, int Length, string Target);

    readonly List<Link> links = new();
    readonly Dictionary<string, int> headings = new();
    readonly StringBuilder rtf = new();
    /// <summary>How many characters the rich text being written will have, which is where the next one goes.</summary>
    int length;
    Link? pressed;

    public event Action<string>? LinkOpened;

    public HelpPage()
    {
        ReadOnly = true;
        BorderStyle = BorderStyle.None;
        DetectUrls = false;
        ScrollBars = RichTextBoxScrollBars.Vertical;
        Font = Theme.Ui(10.5f);
        AccessibleName = "Help page";
        TakeColors();
    }

    /// <summary>The panel's see-through fill worked out over the window, since a text box must be opaque.</summary>
    static Color Paper => Theme.Mix(Theme.Dialog, Theme.Alpha(Theme.PanelFill, 255), Theme.PanelFill.A / 255f);
    static Color MarkColor => Theme.Mix(Paper, Theme.Accent, 0.3f);

    internal IReadOnlyList<Link> Links => links;

    /// <summary>Takes the theme's colors; the page is drawn in them the next time it is shown.</summary>
    public void TakeColors()
    {
        BackColor = Paper;
        ForeColor = Theme.Body;
        ThemeScrollBar();
    }

    void ThemeScrollBar()
    {
        if (IsHandleCreated) SetWindowTheme(Handle, Theme.IsDark ? "DarkMode_Explorer" : "Explorer", null);
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        ThemeScrollBar();
        FitText();
    }

    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        FitText();
    }

    /// <summary>Lines stay short enough to read in a wide window.</summary>
    void FitText()
    {
        if (IsHandleCreated && ClientSize.Width > 0) RightMargin = Math.Clamp(ClientSize.Width - LogicalToDeviceUnits(12), 40, LogicalToDeviceUnits(760));
    }

    /// <summary>Shows a topic from its top with every one of <paramref name="marks"/> marked, scrolled to the first when it is further down.</summary>
    public void ShowTopic(HelpTopic topic, IReadOnlyList<string> marks)
    {
        Write(topic);
        SendMessage(Handle, WM_SETREDRAW, 0, 0);
        try
        {
            Rtf = rtf.ToString();
            var first = Mark(marks);
            Select(0, 0);
            ScrollTo(0);
            if (first >= 0 && GetPositionFromCharIndex(first).Y > ClientSize.Height - LogicalToDeviceUnits(40)) ScrollTo(first);
        }
        finally
        {
            SendMessage(Handle, WM_SETREDRAW, 1, 0);
            Invalidate();
        }
    }

    /// <summary>Brings a heading inside the topic to the top of the page.</summary>
    public void ShowHeading(string anchor)
    {
        if (headings.TryGetValue(anchor, out var start)) ScrollTo(start);
    }

    void ScrollTo(int character) =>
        SendMessage(Handle, EM_LINESCROLL, 0, GetLineFromCharIndex(character) - (int)SendMessage(Handle, EM_GETFIRSTVISIBLELINE, 0, 0));

    /// <summary>Marks the searched words and returns where the first is, or -1.</summary>
    int Mark(IReadOnlyList<string> marks)
    {
        var text = Text;
        var first = -1;
        foreach (var mark in marks)
            for (var at = text.IndexOf(mark, StringComparison.CurrentCultureIgnoreCase); at >= 0; at = text.IndexOf(mark, at + mark.Length, StringComparison.CurrentCultureIgnoreCase))
            {
                Select(at, mark.Length);
                SelectionBackColor = MarkColor;
                SelectionColor = Theme.Text;
                if (first < 0 || at < first) first = at;
            }

        return first;
    }

    // Sizes are in half points and distances in twentieths of a point. The room between paragraphs goes before them:
    // room after one would be marked along with its last line.
    void Write(HelpTopic topic)
    {
        links.Clear();
        headings.Clear();
        rtf.Clear();
        length = 0;
        rtf.Append(@"{\rtf1\ansi\deff0\uc1{\fonttbl{\f0 ").Append(Theme.Ui(10).Name).Append(@";}{\f1 ").Append(Theme.Ui(10, FontStyle.Bold).Name)
            .Append(@";}{\f2 ").Append(Theme.Mono(10).Name).Append(@";}}{\colortbl;");
        foreach (var color in new[] { Theme.Text, Theme.Body, Theme.AccentInk }) rtf.Append($@"\red{color.R}\green{color.G}\blue{color.B};");
        rtf.Append('}');
        Paragraph("", @"\f1\fs34\cf1 ", topic.Title);
        var lines = topic.Body.Split('\n');
        for (var i = 0; i < lines.Length; i++)
        {
            var line = lines[i].Trim();
            if (line.Length == 0 || line.StartsWith("|--")) continue;
            if (line.StartsWith("#### "))
            {
                headings[HelpContent.Slug(line[5..])] = length;
                Paragraph(@"\sb300", @"\f1\fs24\cf1 ", line[5..]);
            }
            else if (line.StartsWith("- ")) Paragraph(@"\li320\fi-240\tx320\sb80", Plain, line[2..], "•");
            else if (NumberPattern().Match(line) is { Success: true } number) Paragraph(@"\li400\fi-320\tx400\sb80", Plain, line[number.Length..], number.Value.Trim());
            // Columns set with a tab rather than a table, so the second one wraps with the window.
            else if (line.StartsWith('|') && line.Trim('|').Split('|', 2) is [var left, var right]) Paragraph(@"\li2900\fi-2900\tx2900\sb70", i + 1 < lines.Length && lines[i + 1].StartsWith("|--") ? @"\f1\fs21\cf1 " : Plain, right.Trim(), left.Trim());
            else Paragraph(@"\sb140", Plain, line);
        }

        rtf.Append('}');
    }

    const string Plain = @"\f0\fs21\cf2 ";

    void Paragraph(string layout, string look, string text, string? lead = null)
    {
        rtf.Append(@"\pard\sl264\slmult1").Append(layout).Append('{').Append(look);
        if (lead is not null)
        {
            Inline(lead);
            rtf.Append(@"\tab ");
            length++;
        }

        Inline(text);
        rtf.Append(@"}\par ");
        length++;
    }

    void Inline(string text)
    {
        var at = 0;
        foreach (Match match in InlinePattern().Matches(text))
        {
            Characters(text[at..match.Index]);
            at = match.Index + match.Length;
            if (match.Groups[1].Success)
            {
                rtf.Append(@"{\f1\cf1 ");
                Inline(match.Groups[1].Value);
            }
            else if (match.Groups[2].Success)
            {
                rtf.Append(@"{\f2\fs20\cf1 ");
                Characters(match.Groups[2].Value);
            }
            else
            {
                rtf.Append(@"{\ul\cf3 ");
                links.Add(new Link(length, match.Groups[3].Length, match.Groups[4].Value));
                Characters(match.Groups[3].Value);
            }

            rtf.Append('}');
        }

        Characters(text[at..]);
    }

    void Characters(string text)
    {
        length += text.Length;
        foreach (var c in text)
        {
            if (c is '\\' or '{' or '}') rtf.Append('\\').Append(c);
            else if (c < 128) rtf.Append(c);
            else rtf.Append(@"\u").Append((short)c).Append('?');
        }
    }

    [GeneratedRegex(@"\*\*(.+?)\*\*|`([^`]+)`|\[([^\]]+)\]\(([^)\s]+)\)")]
    private static partial Regex InlinePattern();

    [GeneratedRegex(@"^\d+\. ")]
    private static partial Regex NumberPattern();

    /// <summary>The link under a point. The control names the nearest character even for a point beside or below the text.</summary>
    internal Link? LinkAt(Point point)
    {
        var at = GetCharIndexFromPosition(point);
        var index = links.FindIndex(link => at >= link.Start && at < link.Start + link.Length);
        if (index < 0) return null;
        var from = GetPositionFromCharIndex(at);
        var to = GetPositionFromCharIndex(at + 1);
        var inside = point.Y >= from.Y && point.Y < from.Y + LogicalToDeviceUnits(22) && point.X >= from.X - 1 && (to.Y != from.Y || point.X <= to.X);
        return inside ? links[index] : null;
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        pressed = e.Button == MouseButtons.Left ? LinkAt(e.Location) : null;
        base.OnMouseDown(e);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        // Dragging across a link selects its text instead.
        if (pressed is { } link && SelectionLength == 0 && LinkAt(e.Location) == link) LinkOpened?.Invoke(link.Target);
        pressed = null;
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Enter && links.FindIndex(link => SelectionStart >= link.Start && SelectionStart <= link.Start + link.Length) is >= 0 and var index)
        {
            e.Handled = true;
            LinkOpened?.Invoke(links[index].Target);
            return;
        }

        base.OnKeyDown(e);
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WM_SETCURSOR && ((long)m.LParam & 0xFFFF) == WindowChrome.HTCLIENT && LinkAt(PointToClient(MousePosition)) is not null)
        {
            Cursor.Current = Cursors.Hand;
            m.Result = 1;
            return;
        }

        base.WndProc(ref m);
    }

    internal static IReadOnlyList<string> SelfCheck()
    {
        var errors = new List<string>();
        var (dark, accent) = (Theme.IsDark, Theme.CurrentTint.Name);
        try
        {
            foreach (var theme in new[] { true, false })
                foreach (var tint in Theme.Tints)
                {
                    Theme.Apply(theme, tint.Name);
                    var name = $"help: {tint.Name} ({(theme ? "dark" : "light")})";
                    if (Theme.Contrast(Theme.Text, MarkColor) < 4.5) errors.Add($"{name}: marked words are below 4.5:1");
                    if (Theme.Contrast(Theme.AccentInk, Paper) < 4.5) errors.Add($"{name}: links are below 4.5:1");
                }
        }
        finally { Theme.Apply(dark, accent); }
        return errors;
    }

    const int WM_SETREDRAW = 0x000B, WM_SETCURSOR = 0x0020, EM_LINESCROLL = 0x00B6, EM_GETFIRSTVISIBLELINE = 0x00CE;

    [DllImport("user32.dll", EntryPoint = "SendMessageW")]
    static extern nint SendMessage(IntPtr window, int message, nint wParam, nint lParam);

    [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
    static extern int SetWindowTheme(IntPtr window, string? application, string? ids);
}
