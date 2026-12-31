using System.Drawing.Drawing2D;

namespace VideoTrimmer;

/// <summary>
/// Help → VideoTrimmer Help (F1): docs/HELP.md, searchable, drawn from the copy built into VideoTrimmer so it works
/// without the internet. Links between topics stay in the window; other links open in the browser.
/// </summary>
sealed partial class HelpWindow : Form, ISurface
{
    readonly WindowMemory memory;
    readonly Form? main;
    readonly Action<IWin32Window, string> openPage;
    readonly HelpPane side = new() { AccessibleName = "Topics and links" };
    readonly HelpPane paper = new() { AccessibleName = "Page" };
    readonly GlassLabel heading = new() { Text = "VideoTrimmer Help", Font = Theme.Ui(12.75f, FontStyle.Bold), OnPanel = true };
    readonly GlassLabel version = new() { Text = "Version " + UpdateService.CurrentVersion, Font = Theme.Ui(9), ForeColor = Theme.Muted, OnPanel = true };
    readonly DarkField search = new(new HintTextBox { Hint = "Search help", Font = Theme.Ui(10), AccessibleName = "Search help" }) { OnPanel = true };
    readonly TopicList list = new() { AccessibleName = "Help topics", OnPanel = true };
    readonly HelpPage page = new();
    readonly GlassButton[] links;
    readonly GlassToolTip tips = new();
    IReadOnlyList<HelpTopic> shown = HelpContent.Topics;
    HelpTopic? current;
    string[] marks = [];

    /// <param name="main">The window to open over when there is no remembered place.</param>
    /// <param name="openPage">Opens a web page, or tells the person its address.</param>
    public HelpWindow(Form? main, WindowPlaces? places, Action<IWin32Window, string> openPage)
    {
        this.main = main;
        this.openPage = openPage;
        memory = new WindowMemory(this, "Help", places);
        Text = "VideoTrimmer Help";
        using (var stream = typeof(HelpWindow).Assembly.GetManifestResourceStream("VideoTrimmer.ico")!)
            Icon = new System.Drawing.Icon(stream);
        StartPosition = FormStartPosition.Manual;
        AutoScaleMode = AutoScaleMode.None;
        BackColor = Theme.Dialog;
        ForeColor = Theme.Text;
        Font = Theme.Ui(9.75f);
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        links =
        [
            WebLink("Report a problem…", HelpLinks.ReportProblem, "Open a new issue on GitHub, with your VideoTrimmer and Windows versions filled in"),
            WebLink("What's new", HelpLinks.WhatsNew, "The changes in each version, on GitHub"),
            WebLink("VideoTrimmer on GitHub", HelpLinks.Repository, HelpLinks.Repository),
            WebLink("Warm Butter Design", HelpLinks.WarmButter, HelpLinks.WarmButter),
        ];
        side.Controls.AddRange([heading, version, search, list, .. links]);
        paper.Controls.Add(page);
        Controls.AddRange([side, paper]);
        search.Box.TextChanged += (_, _) => Search();
        list.Picked += index => Pick(index);
        page.LinkOpened += OpenLink;
        ActiveControl = search.Box;
        Theme.Changed += OnThemeChanged;
        ShowTopics();
    }

    public Color Surface => Theme.Dialog;

    int S(int logical) => LogicalToDeviceUnits(logical);

    GlassButton WebLink(string text, string address, string tip)
    {
        var link = new GlassButton
        {
            Text = text, Kind = ButtonKind.Quiet, AlignLeft = true, ForeColor = Theme.AccentInk, OnPanel = true,
            AccessibleName = text, AccessibleRole = AccessibleRole.Link, AccessibleDescription = tip,
        };
        link.Click += (_, _) => openPage(this, address);
        tips.SetToolTip(link, tip);
        return link;
    }

    void ShowTopics()
    {
        list.SetTopics(shown);
        list.SelectedIndex = shown.ToList().IndexOf(current!);
    }

    /// <summary>Shows the topic that holds <paramref name="anchor"/>, a GitHub heading anchor, and goes to that heading.</summary>
    public bool ShowTopic(string anchor)
    {
        anchor = anchor.TrimStart('#').ToLowerInvariant();
        if (HelpContent.Find(anchor) is not { } topic) return false;
        if (!shown.Contains(topic)) search.Box.Clear();
        Pick(shown.ToList().IndexOf(topic));
        page.ShowHeading(anchor);
        return true;
    }

    void Pick(int index)
    {
        if (index < 0 || index >= shown.Count) return;
        current = shown[index];
        list.SelectedIndex = index;
        list.ScrollToSelected();
        if (IsHandleCreated) page.ShowTopic(current, marks);
    }

    internal void SearchFor(string words) => search.Box.Text = words;

    /// <summary>Lists the topics that have every word, and marks the words on the page.</summary>
    void Search()
    {
        var words = search.Box.Text.Split(' ', StringSplitOptions.RemoveEmptyEntries).Where(word => word.Length > 1).ToArray();
        // What was typed is marked as a whole, and the longer words on their own; "in" would light up half the page.
        marks = words.Where(word => word.Length > 2).Prepend(string.Join(' ', words)).Where(word => word.Length > 2).Distinct().ToArray();
        shown = HelpContent.Topics.Where(topic => words.All(word => topic.SearchText.Contains(word, StringComparison.CurrentCultureIgnoreCase))).ToList();
        ShowTopics();
        // The page stays on its topic when that one still matches, drawn again for the new marks.
        Pick(Math.Max(0, shown.ToList().IndexOf(current!)));
    }

    /// <summary>A link in a topic: another topic, a file in the repository, or a web page.</summary>
    void OpenLink(string target)
    {
        if (!target.StartsWith('#') || !ShowTopic(target)) openPage(this, HelpLinks.Page(target));
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        var searching = search.Box.Focused;
        switch (keyData)
        {
            case Keys.Escape when searching && search.Box.TextLength > 0:
                search.Box.Clear();
                return true;
            case Keys.Escape:
                Close();
                return true;
            case Keys.Down or Keys.Up when searching:
                Pick(list.SelectedIndex + (keyData == Keys.Down ? 1 : -1));
                return true;
            case Keys.Enter when searching:
                // Nothing to press; Windows would only beep.
                return true;
            default:
                return base.ProcessCmdKey(ref msg, keyData);
        }
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        WindowChrome.Colors(this);
        MinimumSize = new Size(S(700), S(420));
        Size = new Size(S(1040), S(740));
        if (memory.Restore()) return;
        var over = main?.Bounds ?? Screen.FromPoint(MousePosition).WorkingArea;
        Bounds = WindowPlace.Inside(new Rectangle(over.Left + (over.Width - Width) / 2, over.Top + (over.Height - Height) / 2, Width, Height), Screen.FromRectangle(over).WorkingArea);
    }

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        Pick(Math.Max(0, list.SelectedIndex));
    }

    protected override void OnDpiChanged(DpiChangedEventArgs e)
    {
        base.OnDpiChanged(e);
        MinimumSize = new Size(S(700), S(420));
        PerformLayout();
    }

    protected override void OnLayout(LayoutEventArgs levent)
    {
        base.OnLayout(levent);
        // The base constructor lays out before the links exist.
        if (links is null) return;
        var margin = S(14);
        var height = Math.Max(S(40), ClientSize.Height - margin * 2);
        side.SetBounds(margin, margin, S(270), height);
        paper.SetBounds(side.Right + S(10), margin, Math.Max(S(40), ClientSize.Width - margin - side.Right - S(10)), height);
        page.SetBounds(S(26), S(20), paper.Width - S(26) - S(6), height - S(40));

        var inner = side.Width - S(12) * 2;
        heading.SetBounds(S(16), S(14), inner - S(4), S(22));
        version.SetBounds(S(16), heading.Bottom, inner - S(4), S(18));
        search.SetBounds(S(12), version.Bottom + S(10), inner, S(32));
        var bottom = height - S(10);
        foreach (var link in Enumerable.Reverse(links))
        {
            link.SetBounds(S(8), bottom - S(26), link.PreferredWidth(), S(26));
            bottom = link.Top;
        }

        var top = search.Bottom + S(4);
        list.SetBounds(S(12), top, inner, Math.Max(S(40), bottom - S(8) - top));
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(Surface);
        FocusRing.Paint(e.Graphics, this);
    }

    void OnThemeChanged()
    {
        if (IsDisposed) return;
        Theme.Recolor(this);
        BackColor = Theme.Dialog;
        foreach (var link in links) link.ForeColor = Theme.AccentInk;
        version.ForeColor = Theme.Muted;
        page.TakeColors();
        if (!IsHandleCreated) return;
        WindowChrome.Colors(this);
        if (current is not null) page.ShowTopic(current, marks);
        Invalidate(true);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            Theme.Changed -= OnThemeChanged;
            tips.Dispose();
        }

        base.Dispose(disposing);
    }

    /// <summary>One of the window's two glass panels.</summary>
    sealed class HelpPane : GlassControl
    {
        protected override void OnPaint(PaintEventArgs e)
        {
            PaintBase(e.Graphics);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            PaintUtil.Panel(e.Graphics, ClientRectangle, S(10));
            FocusRing.Paint(e.Graphics, this);
        }
    }
}

/// <summary>The topics under their groups' names, in the look of <see cref="SideTabs"/>. Scrolls with the wheel or its thumb.</summary>
sealed class TopicList : Picker
{
    readonly List<(string Name, int Top)> groups = new();
    int[] tops = [];
    int content;
    int scroll;
    int? grab;

    public TopicList()
    {
        Font = Theme.Ui(9.75f);
        AccessibleRole = AccessibleRole.List;
    }

    protected override bool Vertical => true;
    protected override AccessibleRole ItemRole => AccessibleRole.ListItem;
    // The ring goes around the chosen topic, not the whole list.
    protected override bool RingsWhenFocused => false;

    int MaxScroll => Math.Max(0, content - ClientSize.Height);
    internal bool SelectedInView => Cell(selected) is var cell && cell.Top >= 0 && cell.Bottom <= ClientSize.Height;

    public void SetTopics(IReadOnlyList<HelpTopic> topics)
    {
        groups.Clear();
        tops = new int[topics.Count];
        content = 0;
        for (var i = 0; i < topics.Count; i++)
        {
            if (i == 0 || topics[i].Group != topics[i - 1].Group)
            {
                content += S(10);
                groups.Add((topics[i].Group, content));
                content += S(22);
            }

            tops[i] = content;
            content += S(30);
        }

        content += S(3);
        hover = -1;
        Items = topics.Select(topic => topic.Title).ToArray();
        ScrollBy(0);
    }

    public void ScrollToSelected()
    {
        if (selected < 0 || selected >= tops.Length) return;
        // The first topic of a group brings the group's name along.
        var first = groups.Any(group => tops[selected] - group.Top == S(22));
        var top = tops[selected] - (first ? S(32) : S(3));
        var bottom = tops[selected] + S(31);
        ScrollBy(top < scroll ? top - scroll : Math.Max(0, bottom - ClientSize.Height - scroll));
    }

    void ScrollBy(int distance)
    {
        scroll = Math.Clamp(scroll + distance, 0, MaxScroll);
        Invalidate();
    }

    protected override RectangleF Cell(int index) => new(S(2), tops[index] - scroll, Width - S(MaxScroll > 0 ? 12 : 4), S(28));

    RectangleF Thumb()
    {
        var height = Math.Max(S(24), ClientSize.Height * ClientSize.Height / Math.Max(1, content));
        return new RectangleF(ClientSize.Width - S(4), (ClientSize.Height - height) * (scroll / (float)Math.Max(1, MaxScroll)), S(4), height);
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        ScrollBy(0);
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        ScrollBy(-e.Delta * S(60) / 120);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        Focus();
        if (e.Button == MouseButtons.Left && MaxScroll > 0 && e.X >= ClientSize.Width - S(10)) grab = e.Y - (int)Thumb().Top;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (grab is not { } offset) return;
        var travel = ClientSize.Height - Thumb().Height;
        if (travel > 0) ScrollBy((int)((e.Y - offset) / travel * MaxScroll) - scroll);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        var dragged = grab is not null;
        grab = null;
        if (!dragged) base.OnMouseUp(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        PaintBase(g);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        if (items.Length == 0)
            TextRenderer.DrawText(g, "No topic mentions that.", Font, new Rectangle(0, S(20), Width, S(24)), Theme.Muted, Line | TextFormatFlags.HorizontalCenter);
        foreach (var (name, top) in groups)
            TextRenderer.DrawText(g, name, Theme.Ui(9, FontStyle.Bold), new Rectangle(S(12), top - scroll, Width - S(24), S(20)), Theme.Muted, Line | TextFormatFlags.Left);
        for (var i = 0; i < items.Length; i++)
        {
            var cell = Rectangle.Round(Cell(i));
            if (cell.Bottom < 0 || cell.Top > ClientSize.Height) continue;
            var on = i == selected;
            if (on || i == hover) PaintUtil.Fill(g, cell, S(7), on ? Theme.TabSelected : Theme.TabHover);
            if (on) PaintUtil.Fill(g, new RectangleF(cell.Left, cell.Top + (cell.Height - S(14)) / 2f, S(3), S(14)), S(3) / 2f, Theme.SelectionMark);
            TextRenderer.DrawText(g, items[i], on ? Theme.Ui(Font.SizeInPoints, FontStyle.Bold) : Font,
                new Rectangle(cell.Left + S(10), cell.Top, cell.Width - S(16), cell.Height), Theme.Text, Line | TextFormatFlags.Left);
            if (on && Focused && ShowFocusCues) PaintUtil.Ring(g, cell, S(8), S(2));
        }

        if (MaxScroll > 0) PaintUtil.Fill(g, Thumb(), S(2), Theme.ScrollThumb);
    }
}

/// <summary>A text box that says what it is for while it is empty, also with the caret in it, which Windows' own hint doesn't.</summary>
sealed class HintTextBox : TextBox
{
    public string Hint { get; set; } = "";

    protected override void OnTextChanged(EventArgs e)
    {
        base.OnTextChanged(e);
        Invalidate();
    }

    protected override void WndProc(ref Message m)
    {
        const int WM_PAINT = 0x000F, WM_PRINTCLIENT = 0x0318;
        base.WndProc(ref m);
        if (m.Msg is not (WM_PAINT or WM_PRINTCLIENT) || TextLength > 0) return;
        using var g = m.Msg == WM_PAINT ? Graphics.FromHwnd(Handle) : Graphics.FromHdc(m.WParam);
        TextRenderer.DrawText(g, Hint, Font, new Rectangle(LogicalToDeviceUnits(1), 0, ClientSize.Width, ClientSize.Height), Theme.Muted, BackColor,
            TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
    }
}
