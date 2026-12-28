namespace VideoTrimmer;

/// <summary>
/// A small dialog drawn as one rounded card, as in WB Tunes: a title, words, and its buttons at the bottom right with the
/// main one last. Enter presses the focused button and Esc the one that cancels. It can be dragged from anywhere that
/// isn't a control.
/// </summary>
class GlassCard : Form, ISurface
{
    readonly GlassLabel heading = new() { Font = Theme.Ui(12.75f, FontStyle.Bold), Wrap = true, PartOfCaption = true };
    readonly List<Control> body = new();
    readonly List<GlassButton> buttons = new();
    GlassLabel? icon;
    bool squareCorners;

    public GlassCard(string title)
    {
        Text = title;
        FormBorderStyle = FormBorderStyle.None;
        ControlBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        AutoScaleMode = AutoScaleMode.None;
        BackColor = Theme.Dialog;
        ForeColor = Theme.Text;
        Font = Theme.Ui(9.75f);
        KeyPreview = true;
        AccessibleRole = AccessibleRole.Dialog;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
        heading.Text = title;
        Controls.Add(heading);
    }

    public Color Surface => Theme.Dialog;

    /// <summary>The card's width before scaling.</summary>
    protected virtual int CardWidth => 460;

    /// <summary>The buttons from left to right.</summary>
    public IReadOnlyList<GlassButton> Buttons => buttons;

    /// <summary>An icon in front of the title, for errors and warnings.</summary>
    public void SetIcon(string glyph, Color color)
    {
        icon = new GlassLabel { Text = glyph, Font = Theme.Glyph(13.5f), ForeColor = color, PartOfCaption = true, AccessibleRole = AccessibleRole.Graphic };
        Controls.Add(icon);
    }

    public void AddText(string text)
    {
        AccessibleDescription = string.IsNullOrEmpty(AccessibleDescription) ? text : AccessibleDescription + "\n" + text;
        Add(new GlassLabel { Text = text, ForeColor = Theme.Body, Wrap = true, PartOfCaption = true });
    }

    /// <summary>Adds something under the title; labels are measured, other controls keep their height.</summary>
    protected void Add(Control control)
    {
        body.Add(control);
        Controls.Add(control);
    }

    public GlassButton AddButton(string label, DialogResult result, ButtonKind kind = ButtonKind.Glass, bool cancels = false)
    {
        var button = new GlassButton { Text = label, Kind = kind, DialogResult = result, AccessibleName = label };
        button.Click += (_, _) =>
        {
            DialogResult = result;
            // Only a modal dialog closes by its result.
            if (!Modal) Close();
        };
        buttons.Add(button);
        Controls.Add(button);
        if (cancels) CancelButton = button;
        if (kind != ButtonKind.Glass) ActiveControl = button;
        if (kind == ButtonKind.Primary) AcceptButton = button;
        return button;
    }

    protected int S(int logical) => LogicalToDeviceUnits(logical);

    protected override CreateParams CreateParams
    {
        get
        {
            var parameters = base.CreateParams;
            parameters.ClassStyle |= 0x20000; // CS_DROPSHADOW
            return parameters;
        }
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        WindowChrome.Colors(this);
        squareCorners = !WindowChrome.Round(Handle);
        LayoutCard();
    }

    protected override void OnDpiChanged(DpiChangedEventArgs e)
    {
        base.OnDpiChanged(e);
        LayoutCard();
    }

    void LayoutCard()
    {
        var left = S(24);
        var width = S(CardWidth) - left * 2;
        var y = S(22);
        var titleLeft = left;
        if (icon is not null)
        {
            icon.SetBounds(left, y, S(20), S(24));
            titleLeft += S(30);
        }

        var titleWidth = left + width - titleLeft;
        heading.SetBounds(titleLeft, y, titleWidth, Math.Max(S(24), heading.MeasureHeight(titleWidth)));
        y = heading.Bottom;
        for (var i = 0; i < body.Count; i++)
        {
            y += S(i == 0 ? 8 : 12);
            body[i].SetBounds(left, y, width, body[i] is GlassLabel label ? label.MeasureHeight(width) : body[i].Height);
            y = body[i].Bottom;
        }

        y += S(22);
        var right = left + width;
        foreach (var button in Enumerable.Reverse(buttons))
        {
            var buttonWidth = Math.Max(S(84), button.PreferredWidth());
            button.SetBounds(right - buttonWidth, y, buttonWidth, S(32));
            right = button.Left - S(8);
        }

        Size = new Size(S(CardWidth), y + S(32) + S(22));
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button == MouseButtons.Left) WindowChrome.Drag(this);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(Surface);
        if (squareCorners)
        {
            using var border = new Pen(Theme.DialogBorder);
            e.Graphics.DrawRectangle(border, 0, 0, Width - 1, Height - 1);
        }

        FocusRing.Paint(e.Graphics, this);
    }
}

/// <summary>
/// Stands in for <see cref="System.Windows.Forms.MessageBox"/> everywhere in the app, so every question is a glass card
/// rather than the system box. The calls keep their usual shape and results.
/// </summary>
static class MessageBox
{
    public static DialogResult Show(string text, string caption, MessageBoxButtons buttons, MessageBoxIcon icon) => Show(null, text, caption, buttons, icon);

    /// <param name="action">What the main button does, as its label ("Replace"), for any question.</param>
    /// <param name="decline">The label of the No button.</param>
    public static DialogResult Show(IWin32Window? owner, string text, string caption, MessageBoxButtons buttons, MessageBoxIcon icon, string? action = null, string? decline = null)
    {
        using var card = Create(text, caption, buttons, icon, action, decline);
        if (owner is null)
        {
            card.StartPosition = FormStartPosition.CenterScreen;
            card.ShowInTaskbar = true;
        }

        return card.ShowDialog(owner);
    }

    /// <summary>The card for a message: the usual buttons in the order Cancel, No, then OK or Yes. Agreeing to a warning is red.</summary>
    internal static GlassCard Create(string text, string caption, MessageBoxButtons buttons, MessageBoxIcon icon, string? action = null, string? decline = null)
    {
        var (title, body) = Split(text, caption);
        var card = new GlassCard(title);
        if (icon == MessageBoxIcon.Error) card.SetIcon("\uE783", Theme.Caution);
        else if (icon == MessageBoxIcon.Warning) card.SetIcon("\uE7BA", Theme.Muted);
        if (body.Length > 0) card.AddText(body);
        DialogResult[] choices = buttons switch
        {
            MessageBoxButtons.OK => [DialogResult.OK],
            MessageBoxButtons.OKCancel => [DialogResult.Cancel, DialogResult.OK],
            MessageBoxButtons.YesNo => [DialogResult.No, DialogResult.Yes],
            MessageBoxButtons.YesNoCancel => [DialogResult.Cancel, DialogResult.No, DialogResult.Yes],
            _ => throw new ArgumentOutOfRangeException(nameof(buttons)),
        };
        var main = choices.Length > 1 && icon == MessageBoxIcon.Warning ? ButtonKind.Danger : ButtonKind.Primary;
        for (var i = 0; i < choices.Length; i++)
            card.AddButton(Label(i), choices[i], i == choices.Length - 1 ? main : ButtonKind.Glass, cancels: i == 0);
        return card;

        string Label(int i) => (i == choices.Length - 1 ? action : choices[i] == DialogResult.No ? decline : null) ?? choices[i].ToString();
    }

    /// <summary>The card's bold line: the first paragraph when the message has several, else the caption, else a short message itself.</summary>
    static (string Title, string Body) Split(string text, string caption)
    {
        var paragraphs = text.Split("\n\n", 2);
        if (paragraphs.Length == 2 && paragraphs[0].Length <= 120 && !paragraphs[0].Contains('\n')) return (paragraphs[0].Trim(), paragraphs[1].Trim());
        if (caption != "VideoTrimmer") return (caption, text.Trim());
        return text.Length <= 110 && !text.Contains('\n') ? (text.Trim(), "") : (caption, text.Trim());
    }

    public static IReadOnlyList<string> SelfCheck()
    {
        var errors = new List<string>();
        void Expect(MessageBoxButtons buttons, MessageBoxIcon icon, string order, ButtonKind main)
        {
            using var card = Create("First.\n\nSecond.", "VideoTrimmer", buttons, icon);
            if (string.Join(",", card.Buttons.Select(button => button.Text)) != order) errors.Add($"the buttons of a {buttons} dialog run {order}");
            if (card.Buttons[^1].Kind != main || card.ActiveControl != card.Buttons[^1]) errors.Add($"the last button of a {buttons} {icon} dialog is {main} and focused");
            if (card.CancelButton != card.Buttons[0]) errors.Add($"Esc presses the first button of a {buttons} dialog");
            if (card.Text != "First." || card.AccessibleDescription != "Second.") errors.Add("a dialog's first paragraph is its title");
        }

        Expect(MessageBoxButtons.OK, MessageBoxIcon.Information, "OK", ButtonKind.Primary);
        Expect(MessageBoxButtons.OKCancel, MessageBoxIcon.Question, "Cancel,OK", ButtonKind.Primary);
        Expect(MessageBoxButtons.OKCancel, MessageBoxIcon.Warning, "Cancel,OK", ButtonKind.Danger);
        Expect(MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question, "Cancel,No,Yes", ButtonKind.Primary);
        using var named = Create("Save?", "VideoTrimmer", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question, "Save", "Don't save");
        if (string.Join(",", named.Buttons.Select(button => $"{button.Text}={button.DialogResult}")) != "Cancel=Cancel,Don't save=No,Save=Yes")
            errors.Add("a dialog's buttons can name what they do and still give the usual results");
        return errors;
    }
}

/// <summary>Every keyboard and mouse shortcut on one sheet, opened from the Help menu or with F1.</summary>
sealed class ShortcutsDialog : GlassCard
{
    static readonly (string Keys, string Does)[] Rows =
    [
        ("Space", "Play or pause the edit"),
        (",  and  .", "Previous and next cut"),
        ("←  and  →", "Step one frame (Shift: one second)"),
        ("Home  and  End", "Jump to the segment's in and out"),
        ("I  and  O", "Set in and out at the playhead"),
        ("[  and  ]", "Nudge the nearest edge one frame"),
        ("S", "Split the segment at the playhead"),
        ("N", "Start a new segment at the playhead"),
        ("Delete", "Remove the selected segment"),
        ("Ctrl+click, Shift+click", "Pick several segments to export"),
        ("Ctrl+A,  Esc", "Pick all segments, clear the pick"),
        ("+,  −,  0", "Zoom in, zoom out, fit"),
        ("Ctrl+wheel", "Zoom the timeline at the pointer"),
        ("Shift+click, Alt+click", "Set in or out on the timeline"),
        ("Ctrl+Z,  Ctrl+Y", "Undo and redo a change to the segments"),
        ("Ctrl+N", "New: close the video and start over"),
        ("Ctrl+O,  Ctrl+Shift+O", "Open a video, open a project"),
        ("Ctrl+S,  Ctrl+Shift+S", "Save the project, save it as"),
        ("Ctrl+E", "Export"),
        ("Ctrl+,", "Preferences: theme and accent color"),
        ("F1", "Show this sheet"),
    ];

    readonly WindowMemory memory;

    public ShortcutsDialog(WindowPlaces? places = null) : base("Keyboard shortcuts")
    {
        // Its size comes from what is on it, so only the position is remembered.
        memory = new WindowMemory(this, "Shortcuts", places, resizable: false);
        Add(new Sheet());
        AddButton("OK", DialogResult.OK, ButtonKind.Primary, cancels: true);
    }

    protected override int CardWidth => 520;

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        memory.Restore();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode == Keys.F1) Close();
    }

    sealed class Sheet : GlassControl
    {
        public Sheet()
        {
            PartOfCaption = true;
            AccessibleRole = AccessibleRole.StaticText;
            AccessibleName = string.Join("\n", Rows.Select(row => row.Keys + ": " + row.Does));
            Height = Rows.Length * S(28);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            PaintBase(g);
            using var line = new Pen(Theme.Hairline);
            var rowHeight = Height / Rows.Length;
            for (var i = 0; i < Rows.Length; i++)
            {
                var y = i * rowHeight;
                if (i > 0) g.DrawLine(line, 0, y, Width, y);
                TextRenderer.DrawText(g, Rows[i].Keys, Theme.Ui(9.75f, FontStyle.Bold), new Rectangle(0, y, S(180), rowHeight), Theme.Text, Line | TextFormatFlags.Left);
                TextRenderer.DrawText(g, Rows[i].Does, Theme.Ui(9.75f), new Rectangle(S(188), y, Width - S(188), rowHeight), Theme.Body, Line | TextFormatFlags.Left);
            }
        }
    }
}

/// <summary>
/// Preferences, opened from the Edit menu: sections down the left side, as in WB Tunes. Each choice shows across the app
/// at once; OK keeps it, and Cancel, Esc or closing the window puts the saved look back.
/// </summary>
sealed class PreferencesDialog : Form, ISurface
{
    readonly AppSettings settings;
    readonly WindowMemory memory;
    readonly GlassLabel heading = new() { Text = "Preferences", Font = Theme.Ui(13.5f, FontStyle.Bold) };
    readonly SideTabs tabs = new(("Appearance", "\uE790")) { AccessibleName = "Sections" };
    /// <summary>One page for each tab, in the same order.</summary>
    readonly Control[] pages;
    readonly AppearancePage appearance = new();
    readonly GlassButton ok = new() { Text = "OK", Kind = ButtonKind.Primary, AccessibleName = "OK" };
    readonly GlassButton cancel = new() { Text = "Cancel", AccessibleName = "Cancel" };
    readonly bool savedDark;
    readonly string savedAccent;
    bool dark;
    string accentName;

    /// <param name="places">Where to remember the window's place, whether it closes with OK or Cancel.</param>
    public PreferencesDialog(AppSettings settings, WindowPlaces? places = null)
    {
        this.settings = settings;
        memory = new WindowMemory(this, "Preferences", places);
        Text = "Preferences";
        using (var stream = typeof(PreferencesDialog).Assembly.GetManifestResourceStream("VideoTrimmer.ico")!)
            Icon = new System.Drawing.Icon(stream);
        MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        AutoScaleMode = AutoScaleMode.None;
        BackColor = Theme.Dialog;
        ForeColor = Theme.Text;
        Font = Theme.Ui(9.75f);
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        savedDark = dark = settings.DarkTheme;
        savedAccent = accentName = Theme.FindTint(settings.Accent).Name;
        appearance.Theme.Picked += index =>
        {
            dark = index == 1;
            Preview();
        };
        appearance.Accent.Picked += index =>
        {
            accentName = Theme.Tints[index].Name;
            Preview();
        };
        ok.Click += (_, _) =>
        {
            settings.DarkTheme = dark;
            settings.Accent = accentName;
            DialogResult = DialogResult.OK;
        };
        cancel.Click += (_, _) => DialogResult = DialogResult.Cancel;
        AcceptButton = ok;
        CancelButton = cancel;
        pages = [appearance];
        tabs.Picked += ShowPage;
        Controls.Add(heading);
        Controls.Add(tabs);
        Controls.AddRange(pages);
        Controls.AddRange([cancel, ok]);
        ShowPage(0);
        ActiveControl = tabs;
        Theme.Changed += OnThemeChanged;
        ShowChoices();
    }

    public Color Surface => Theme.Dialog;

    int S(int logical) => LogicalToDeviceUnits(logical);

    void ShowPage(int index)
    {
        tabs.SelectedIndex = index;
        for (var i = 0; i < pages.Length; i++) pages[i].Visible = i == index;
    }

    void Preview()
    {
        Theme.Apply(dark, accentName);
        ShowChoices();
    }

    void ShowChoices()
    {
        appearance.Theme.SelectedIndex = dark ? 1 : 0;
        appearance.Accent.SelectedIndex = Array.FindIndex(Theme.Tints, tint => tint.Name == accentName);
    }

    void OnThemeChanged()
    {
        if (IsDisposed) return;
        Theme.Recolor(this);
        BackColor = Theme.Dialog;
        if (IsHandleCreated) WindowChrome.Colors(this);
        Invalidate(true);
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        WindowChrome.Colors(this);
        MinimumSize = new Size(S(720), S(400));
        Size = new Size(S(760), S(460));
        memory.Restore();
    }

    protected override void OnDpiChanged(DpiChangedEventArgs e)
    {
        base.OnDpiChanged(e);
        MinimumSize = new Size(S(720), S(400));
        PerformLayout();
    }

    protected override void OnLayout(LayoutEventArgs levent)
    {
        base.OnLayout(levent);
        // The base constructor lays out before the pages exist.
        if (pages is null) return;
        var left = S(22);
        var right = ClientSize.Width - S(22);
        heading.SetBounds(left, S(18), right - left, S(24));
        var top = heading.Bottom + S(14);
        var buttonTop = ClientSize.Height - S(20) - S(32);
        ok.SetBounds(right - S(84), buttonTop, S(84), S(32));
        cancel.SetBounds(ok.Left - S(8) - S(84), buttonTop, S(84), S(32));
        var edge = S(SideTabs.Edge);
        var height = Math.Max(S(40), buttonTop - S(16) - top);
        tabs.SetBounds(left - edge, top - edge, S(180) + edge * 2, height + edge);
        var pageLeft = left + S(180) + S(20);
        // The first row of a page lines up with the first tab.
        foreach (var page in pages) page.SetBounds(pageLeft, top, Math.Max(S(40), right - pageLeft), height);
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        // The arrow keys and Tab start from the sections.
        if (!tabs.Focused) tabs.Focus();
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        Theme.Changed -= OnThemeChanged;
        if (DialogResult != DialogResult.OK) Theme.Apply(savedDark, savedAccent);
        base.OnFormClosed(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(Surface);
        FocusRing.Paint(e.Graphics, this);
    }

    sealed class AppearancePage : GlassControl
    {
        public Segmented Theme { get; } = new() { Items = ["Light", "Dark"], AccessibleName = "Theme" };
        public Swatches Accent { get; } = new() { AccessibleName = "Accent color" };
        readonly GlassLabel hint = new() { Text = "Changes show right away; Cancel puts back the saved look.", ForeColor = VideoTrimmer.Theme.Faint, Wrap = true };

        public AppearancePage()
        {
            AccessibleName = "Appearance";
            Controls.AddRange([Theme, Accent, hint]);
        }

        int LabelWidth => S(120);
        int AccentTop => S(32) + S(12);

        protected override void OnLayout(LayoutEventArgs levent)
        {
            base.OnLayout(levent);
            if (hint is null) return;
            Theme.SetBounds(LabelWidth, 0, S(180), S(32));
            Accent.SetBounds(LabelWidth - S(Swatches.Edge), AccentTop, Math.Max(S(40), Width - LabelWidth + S(Swatches.Edge)), S(40));
            var width = Math.Max(S(40), Width - LabelWidth);
            hint.SetBounds(LabelWidth, AccentTop + S(40) + S(12), width, hint.MeasureHeight(width));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            PaintBase(e.Graphics);
            TextRenderer.DrawText(e.Graphics, "Theme", Font, new Rectangle(0, 0, LabelWidth, S(32)), VideoTrimmer.Theme.Muted, Line | TextFormatFlags.Left);
            TextRenderer.DrawText(e.Graphics, "Accent", Font, new Rectangle(0, AccentTop, LabelWidth, S(40)), VideoTrimmer.Theme.Muted, Line | TextFormatFlags.Left);
            FocusRing.Paint(e.Graphics, this);
        }
    }

    /// <summary>
    /// Opens the real dialog out of sight, changes every setting, and closes it each way: Cancel and the window's close
    /// button must put everything back, and OK must save it.
    /// </summary>
    public static IReadOnlyList<string> SelfCheck()
    {
        var errors = new List<string>();
        var (startDark, startAccent) = (Theme.IsDark, Theme.CurrentTint.Name);
        var folder = Path.Combine(Path.GetTempPath(), "vt-preferences-check-" + Guid.NewGuid().ToString("N"));
        var path = Path.Combine(folder, "settings.json");
        static string[] Values(AppSettings settings) =>
            typeof(AppSettings).GetProperties().Where(p => p.CanWrite).Select(p => p.Name + "=" + p.GetValue(settings)).ToArray();
        try
        {
            foreach (var (way, close, keeps) in new (string, Action<PreferencesDialog>, bool)[]
            {
                ("Cancel", d => d.cancel.PerformClick(), false),
                ("Esc", d => d.ProcessDialogKey(Keys.Escape), false),
                ("the close button", d => d.Close(), false),
                ("OK", d => d.ok.PerformClick(), true),
                ("Enter", d => d.ProcessDialogKey(Keys.Enter), true),
            })
            {
                var settings = new AppSettings { DarkTheme = true, Accent = "Mint" };
                settings.Save(path);
                Theme.Apply(settings.DarkTheme, settings.Accent);
                var before = Values(settings);
                using var dialog = new PreferencesDialog(settings) { Opacity = 0 };
                dialog.Shown += (_, _) =>
                {
                    dialog.appearance.Theme.Pick(0);
                    dialog.appearance.Accent.Pick(Array.FindIndex(Theme.Tints, tint => tint.Name == "Sky"));
                    if (Theme.IsDark || Theme.CurrentTint.Name != "Sky") errors.Add("Preferences shows a new theme and accent at once");
                    if (!Values(settings).SequenceEqual(before)) errors.Add("Preferences changes no setting before OK");
                    close(dialog);
                };
                // As MainForm does.
                if (dialog.ShowDialog() == DialogResult.OK) settings.Save(path);
                var saved = Values(AppSettings.Load(path));
                if (keeps && (saved.Intersect(before).Any() || !saved.SequenceEqual(Values(settings)))) errors.Add($"{way} saves every setting");
                if (!keeps && (!saved.SequenceEqual(before) || !Values(settings).SequenceEqual(before))) errors.Add($"{way} puts every setting back");
                if (Theme.IsDark == keeps || Theme.CurrentTint.Name != (keeps ? "Sky" : "Mint")) errors.Add($"{way} leaves the right theme and accent showing");
            }
        }
        finally
        {
            Theme.Apply(startDark, startAccent);
            try { Directory.Delete(folder, recursive: true); } catch (IOException) { }
        }

        return errors;
    }
}
