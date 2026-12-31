using System.Drawing.Drawing2D;

namespace VideoTrimmer;

/// <summary>
/// A control that paints the window's color under itself, so it looks see-through without any real transparency.
/// One that sits on a glass panel adds the panel's tint, which makes it blend into the panel around it.
/// </summary>
abstract class GlassControl : Control, IFocusRinged
{
    protected const TextFormatFlags Line = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine
        | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis;

    static SolidBrush PanelBrush = new(Theme.PanelFill);

    static GlassControl() => Theme.Changed += () =>
    {
        var old = PanelBrush;
        PanelBrush = new SolidBrush(Theme.PanelFill);
        old.Dispose();
    };

    protected GlassControl()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        ForeColor = Theme.Text;
        BackColor = Theme.Base;
    }

    /// <summary>True for a child of a glass panel.</summary>
    public bool OnPanel { get; set; }

    /// <summary>
    /// Lets the pointer fall through to the window, which treats the spot as part of its title bar: empty parts of the top
    /// bar, and the maximize button, which Windows must see as one for snap layouts to open over it.
    /// </summary>
    public bool PartOfCaption { get; set; }

    /// <summary>For a control at the window's top edge: the strip that resizes the window still does so over it.</summary>
    public bool SharesTopEdge { get; set; }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WindowChrome.WM_NCHITTEST && (PartOfCaption || SharesTopEdge && WindowChrome.OnTopEdge(FindForm(), m.LParam)))
        {
            m.Result = WindowChrome.HTTRANSPARENT;
            return;
        }

        base.WndProc(ref m);
    }

    protected void PaintBase(Graphics g)
    {
        Backdrop.Paint(g, this);
        if (OnPanel) g.FillRectangle(PanelBrush, ClientRectangle);
    }

    /// <summary>Whether keyboard focus shows as a ring around the whole control. Fields color their border instead.</summary>
    protected virtual bool RingsWhenFocused => GetStyle(ControlStyles.Selectable) && TabStop;

    public bool ShowsRing => RingsWhenFocused && Focused && ShowFocusCues;
    public virtual int RingRadius => S(9);

    protected int S(int logical) => LogicalToDeviceUnits(logical);

    protected static int TextWidth(string text, Font font) =>
        text.Length == 0 ? 0 : TextRenderer.MeasureText(text, font, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width;

    protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); FocusRing.Track(this); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); FocusRing.Track(this); base.OnLostFocus(e); }

    protected override void OnChangeUICues(UICuesEventArgs e)
    {
        base.OnChangeUICues(e);
        Invalidate();
        FocusRing.Track(this);
    }
}

/// <summary>Painted text. A stock Label cannot show the window through itself.</summary>
sealed class GlassLabel : GlassControl
{
    public GlassLabel()
    {
        Font = Theme.Ui(9.75f);
        TabStop = false;
        AccessibleRole = AccessibleRole.StaticText;
    }

    public ContentAlignment Align { get; set; } = ContentAlignment.MiddleLeft;
    /// <summary>Wraps onto several lines from the top, for the export explanation.</summary>
    public bool Wrap { get; set; }

    // TextBoxControl also breaks inside a word too long for the line, such as a path.
    const TextFormatFlags Wrapped = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl;

    public int MeasureWidth() => TextWidth(Text, Font);

    public int MeasureWidth(string text) => TextWidth(text, Font);

    public int MeasureHeight(int width) => TextRenderer.MeasureText(Text, Font, new Size(Math.Max(40, width), int.MaxValue), Wrapped).Height;

    protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }
    protected override void OnForeColorChanged(EventArgs e) { Invalidate(); base.OnForeColorChanged(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        PaintBase(e.Graphics);
        if (Text.Length == 0) return;
        var flags = Wrap
            ? Wrapped | TextFormatFlags.EndEllipsis
            : Line | Align switch
            {
                ContentAlignment.MiddleRight => TextFormatFlags.Right,
                ContentAlignment.MiddleCenter => TextFormatFlags.HorizontalCenter,
                _ => TextFormatFlags.Left,
            };
        TextRenderer.DrawText(e.Graphics, Text, Font, ClientRectangle, ForeColor, flags);
    }
}

enum ButtonKind { Primary, Glass, Quiet, Danger }

/// <summary>
/// The one button, in four weights: Primary (one per window), Glass (a faint filled control), Quiet (bare until hovered,
/// for tools and icons) and Danger (confirms replacing or deleting). <see cref="IsDropdown"/> draws it as a field instead.
/// </summary>
sealed class GlassButton : GlassControl, IButtonControl
{
    bool hover;
    bool pressed;
    double progress = -1;

    public GlassButton()
    {
        SetStyle(ControlStyles.Selectable, true);
        Font = Theme.Ui(9.75f);
        Cursor = Cursors.Hand;
        TabStop = true;
        AccessibleRole = AccessibleRole.PushButton;
        AccessibleDefaultActionDescription = "Press";
        Size = new Size(120, 32);
    }

    protected override AccessibleObject CreateAccessibilityInstance() => new ButtonAccessibleObject(this);

    public ButtonKind Kind { get; set; } = ButtonKind.Glass;
    public Icon Icon { get; set; }
    /// <summary>A character of Windows' icon font, which must be the button's <see cref="Control.Font"/>, instead of an icon.</summary>
    public string? Glyph { get; set; }
    /// <summary>Square corners, for the window buttons.</summary>
    public bool Square { get; set; }
    /// <summary>A small key cap after the label, such as S for Split.</summary>
    public string? KeyHint { get; set; }
    /// <summary>Muted text after the label of a left-aligned button.</summary>
    public string Detail { get; set; } = "";
    public bool AlignLeft { get; set; }
    /// <summary>A chevron at the right edge: the button opens a menu.</summary>
    public bool Chevron { get; set; }
    /// <summary>A dot in the corner: something is waiting behind this button.</summary>
    public bool Dot { get; set; }
    /// <summary>Icon only, when there is no room for the label.</summary>
    public bool Compact { get; set; }
    /// <summary>A smaller icon, for the close button of a toast.</summary>
    public bool SmallIcon { get; set; }
    public DialogResult DialogResult { get; set; }

    /// <summary>The hover fill of a Quiet button, when it is not the usual one (red for the close button).</summary>
    public Color? HoverFill { get; set; }

    /// <summary>Hover and press for a button whose pointer events go to the window instead (the maximize button).</summary>
    public void ShowPointer(bool hovered, bool down)
    {
        if (hover == hovered && pressed == down) return;
        hover = hovered;
        pressed = down;
        Invalidate();
    }

    /// <summary>0 to 1 fills the button as a progress bar; negative shows it as a normal button.</summary>
    public double Progress
    {
        get => progress;
        set { progress = value; Invalidate(); }
    }

    public void NotifyDefault(bool value) { }

    public void PerformClick()
    {
        if (!Enabled) return;
        OnClick(EventArgs.Empty);
    }

    /// <summary>A left-aligned button that opens a menu is a dropdown.</summary>
    bool IsDropdown => AlignLeft && Chevron;
    /// <summary>Small buttons, up to 28 high, have a slightly tighter corner.</summary>
    int Radius => Square ? 0 : S(IsDropdown || Height <= S(28) ? 7 : 8);
    Font LabelFont => Kind is ButtonKind.Primary or ButtonKind.Danger ? Theme.Ui(Font.SizeInPoints, FontStyle.Bold) : Font;
    protected override bool RingsWhenFocused => !IsDropdown;
    public override int RingRadius => Radius + S(1);

    bool ShowsText => Text.Length > 0 && !Compact;
    bool ShowsHint => !string.IsNullOrEmpty(KeyHint) && !Compact;
    Font HintFont => Theme.Ui(8);
    int IconSize => S(SmallIcon ? 12 : 16);

    /// <summary>The width that fits the icon, label and key hint.</summary>
    public int PreferredWidth()
    {
        var content = ContentWidth();
        return ShowsText ? content + S(Kind == ButtonKind.Quiet ? 10 : 14) * 2 : Math.Max(S(32), content + S(8) * 2);
    }

    int ContentWidth()
    {
        var width = 0;
        if (Icon != Icon.None) width += IconSize;
        if (ShowsText) width += (width > 0 ? S(8) : 0) + TextWidth(Text, LabelFont);
        if (ShowsHint) width += S(8) + TextWidth(KeyHint!, HintFont) + S(10);
        return width;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        PaintBase(g);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        // Square buttons fill to their very edges, which touch the window's.
        var rect = Square ? ClientRectangle : new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
        if (Square) g.PixelOffsetMode = PixelOffsetMode.Half;
        var radius = Radius;
        var text = ForeColor;
        if (progress >= 0)
        {
            PaintUtil.Fill(g, rect, radius, Theme.ControlFill);
            var state = g.Save();
            using (var clip = PaintUtil.Rounded(rect, radius)) g.SetClip(clip, CombineMode.Intersect);
            using (var fill = new SolidBrush(Theme.Alpha(Theme.Accent, 150)))
                g.FillRectangle(fill, 0, 0, (float)(Width * Math.Clamp(progress, 0, 1)), Height);
            g.Restore(state);
        }
        else if (IsDropdown)
        {
            PaintUtil.Fill(g, rect, radius, Enabled ? Theme.DropdownFill : Theme.Alpha(Theme.DropdownFill, Theme.DropdownFill.A / 2));
            PaintUtil.Stroke(g, rect, radius, !Enabled ? Theme.Alpha(Theme.FieldBorder, Theme.FieldBorder.A / 2)
                : Focused ? Theme.AccentInk : hover ? Theme.BorderHover : Theme.FieldBorder);
            if (!Enabled) text = Theme.Faint;
        }
        else if (!Enabled)
        {
            if (Kind != ButtonKind.Quiet) PaintUtil.Fill(g, rect, radius, Theme.Disabled);
            text = Theme.Faint;
        }
        else if (Kind is ButtonKind.Primary or ButtonKind.Danger)
        {
            // Hover and press let the window through a little rather than changing the color.
            var fill = Kind == ButtonKind.Danger ? Theme.DangerFill : Theme.Accent;
            PaintUtil.Fill(g, rect, radius, Theme.Alpha(fill, pressed ? 194 : hover ? 230 : 255));
            text = Kind == ButtonKind.Danger ? Color.White : Theme.OnAccent;
        }
        else if (Kind == ButtonKind.Quiet)
        {
            if (pressed) PaintUtil.Fill(g, rect, radius, HoverFill is { } down ? Theme.Darken(down, 20) : Theme.ControlPressed);
            else if (hover) PaintUtil.Fill(g, rect, radius, HoverFill ?? Theme.ControlHover);
            if (pressed || hover) text = HoverFill is not null ? Color.White : ShowsText ? text : Theme.Text;
        }
        else
        {
            PaintUtil.Fill(g, rect, radius, pressed ? Theme.ControlPressed : hover ? Theme.ControlHover : Theme.ControlFill);
            if (pressed) text = Theme.Body;
        }

        var right = Width - (Chevron ? S(8) + S(14) + S(4) : AlignLeft ? S(10) : S(4));
        var x = AlignLeft ? S(10) : Math.Max(S(4), (Width - ContentWidth()) / 2);
        if (Icon != Icon.None)
        {
            Icons.Draw(g, Icon, new RectangleF(x, (Height - IconSize) / 2f, IconSize, IconSize), text);
            x += IconSize + S(8);
        }

        if (Glyph is not null)
            TextRenderer.DrawText(g, Glyph, Font, ClientRectangle, text, Line & ~TextFormatFlags.EndEllipsis | TextFormatFlags.HorizontalCenter);

        if (ShowsText)
        {
            var width = Math.Min(TextWidth(Text, LabelFont), Math.Max(0, right - x));
            TextRenderer.DrawText(g, Text, LabelFont, new Rectangle(x, 0, width, Height), text, Line | TextFormatFlags.Left);
            x += width + S(8);
        }

        if (ShowsHint && x < right)
        {
            var chipWidth = TextWidth(KeyHint!, HintFont) + S(10);
            var chipHeight = S(18);
            var chip = new Rectangle(x, (Height - chipHeight) / 2, chipWidth, chipHeight);
            PaintUtil.Stroke(g, new RectangleF(chip.X + 0.5f, chip.Y + 0.5f, chip.Width - 1, chip.Height - 1), S(4), Theme.Outline);
            TextRenderer.DrawText(g, KeyHint, HintFont, chip, Enabled ? Theme.Muted : Theme.Faint, Line | TextFormatFlags.HorizontalCenter);
        }
        else if (AlignLeft && Detail.Length > 0 && x < right)
        {
            TextRenderer.DrawText(g, Detail, Theme.Ui(9), new Rectangle(x, 0, right - x, Height), Enabled ? Theme.Muted : Theme.Faint, Line | TextFormatFlags.Left);
        }

        if (Chevron)
            Icons.Draw(g, Icon.Chevron, new RectangleF(Width - S(8) - S(14), (Height - S(14)) / 2f, S(14), S(14)), Enabled ? Theme.Muted : Theme.Faint);
        if (Dot)
        {
            using var dot = new SolidBrush(Theme.Accent);
            g.FillEllipse(dot, Width - S(11), S(4), S(7), S(7));
        }

        FocusRing.Paint(g, this);
    }

    protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }
    protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hover = false; pressed = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { pressed = true; Invalidate(); } base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { pressed = false; Invalidate(); base.OnMouseUp(e); }

    protected override void OnEnabledChanged(EventArgs e)
    {
        Cursor = Enabled ? Cursors.Hand : Cursors.Default;
        base.OnEnabledChanged(e);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Space)
        {
            PerformClick();
            e.Handled = true;
            return;
        }

        base.OnKeyDown(e);
    }

    sealed class ButtonAccessibleObject : ControlAccessibleObject
    {
        readonly GlassButton owner;

        public ButtonAccessibleObject(GlassButton owner) : base(owner) => this.owner = owner;

        public override AccessibleRole Role => AccessibleRole.PushButton;
        public override string Name => owner.AccessibleName ?? owner.Text;
        public override string DefaultAction => "Press";

        public override AccessibleStates State
        {
            get
            {
                var state = AccessibleStates.Focusable;
                if (owner.Focused) state |= AccessibleStates.Focused;
                if (!owner.Enabled) state |= AccessibleStates.Unavailable;
                if (!owner.Visible) state |= AccessibleStates.Invisible;
                return state;
            }
        }

        public override void DoDefaultAction()
        {
            if (!owner.Enabled || !owner.IsHandleCreated) return;
            try
            {
                owner.BeginInvoke(new Action(owner.PerformClick));
            }
            catch (InvalidOperationException)
            {
                // The window closed between the check and the post.
            }
        }
    }
}

/// <summary>
/// Pick one of a few cells. Left and Right (Up and Down when <see cref="Vertical"/>) move the choice, and a screen reader
/// sees one radio button, or tab, per item.
/// Subclasses lay out the cells and paint them.
/// </summary>
abstract class Picker : GlassControl
{
    protected string[] items = [];
    protected int selected;
    protected int hover = -1;

    protected Picker()
    {
        SetStyle(ControlStyles.Selectable, true);
        Cursor = Cursors.Hand;
        TabStop = true;
        AccessibleRole = AccessibleRole.Grouping;
    }

    /// <summary>Raised when the user picks a cell; <see cref="SelectedIndex"/> is not changed for them.</summary>
    public event Action<int>? Picked;

    /// <summary>Picks a cell as a click on it would.</summary>
    internal void Pick(int index) => Picked?.Invoke(index);

    public string[] Items
    {
        get => items;
        set { items = value; Invalidate(); }
    }

    public int SelectedIndex
    {
        get => selected;
        set
        {
            var changed = selected != value;
            selected = value;
            AccessibleDescription = value >= 0 && value < items.Length ? items[value] + " selected" : "";
            Invalidate();
            if (changed && IsHandleCreated && value >= 0 && value < items.Length)
            {
                AccessibilityNotifyClients(AccessibleEvents.StateChange, value);
                AccessibilityNotifyClients(AccessibleEvents.Selection, value);
            }
        }
    }

    protected override AccessibleObject CreateAccessibilityInstance() => new PickerAccessibleObject(this);

    protected abstract RectangleF Cell(int index);

    protected virtual bool Vertical => false;
    protected virtual AccessibleRole ItemRole => AccessibleRole.RadioButton;

    int HitAt(Point point)
    {
        for (var i = 0; i < items.Length; i++)
            if (Cell(i).Contains(point)) return i;
        return -1;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var index = HitAt(e.Location);
        if (index == hover) return;
        hover = index;
        Invalidate();
    }

    protected override void OnMouseLeave(EventArgs e) { hover = -1; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (e.Button != MouseButtons.Left || !Enabled) return;
        var index = HitAt(e.Location);
        if (index >= 0 && index != selected) Picked?.Invoke(index);
    }

    protected override bool IsInputKey(Keys keyData) => keyData == Back || keyData == Forward || base.IsInputKey(keyData);

    Keys Back => Vertical ? Keys.Up : Keys.Left;
    Keys Forward => Vertical ? Keys.Down : Keys.Right;

    protected override void OnKeyDown(KeyEventArgs e)
    {
        var next = e.KeyCode == Back ? selected - 1 : e.KeyCode == Forward ? selected + 1 : -1;
        if (next >= 0 && next < items.Length)
        {
            Picked?.Invoke(next);
            e.Handled = true;
            return;
        }

        base.OnKeyDown(e);
    }

    /// <summary>The control as a group with one radio button per item, so a screen reader can list and pick them.</summary>
    sealed class PickerAccessibleObject : ControlAccessibleObject
    {
        readonly Picker owner;
        ItemAccessibleObject[] children = [];

        public PickerAccessibleObject(Picker owner) : base(owner) => this.owner = owner;

        public override AccessibleRole Role => owner.AccessibleRole;
        public override string? Name => owner.AccessibleName;

        ItemAccessibleObject[] Children()
        {
            if (children.Length != owner.items.Length)
                children = owner.items.Select((_, i) => new ItemAccessibleObject(this, owner, i)).ToArray();
            return children;
        }

        public override int GetChildCount() => owner.items.Length;

        public override AccessibleObject? GetChild(int index) => index >= 0 && index < owner.items.Length ? Children()[index] : null;

        public override AccessibleObject? GetFocused() => owner.Focused ? GetChild(owner.selected) : null;

        public override AccessibleObject? GetSelected() => GetChild(owner.selected);

        public override AccessibleObject? HitTest(int x, int y)
        {
            var index = owner.HitAt(owner.PointToClient(new Point(x, y)));
            return index >= 0 ? GetChild(index) : base.HitTest(x, y);
        }
    }

    sealed class ItemAccessibleObject : AccessibleObject
    {
        readonly PickerAccessibleObject parent;
        readonly Picker owner;
        readonly int index;

        public ItemAccessibleObject(PickerAccessibleObject parent, Picker owner, int index)
        {
            this.parent = parent;
            this.owner = owner;
            this.index = index;
        }

        public override AccessibleObject Parent => parent;
        public override AccessibleRole Role => owner.ItemRole;
        public override string Name => index < owner.items.Length ? owner.items[index] : "";
        public override string DefaultAction => "Select";
        public override Rectangle Bounds => owner.RectangleToScreen(Rectangle.Round(owner.Cell(index)));

        public override AccessibleStates State
        {
            get
            {
                var state = AccessibleStates.Focusable | AccessibleStates.Selectable;
                if (index == owner.selected) state |= AccessibleStates.Checked | AccessibleStates.Selected;
                if (index == owner.selected && owner.Focused) state |= AccessibleStates.Focused;
                if (!owner.Enabled) state |= AccessibleStates.Unavailable;
                if (!owner.Visible) state |= AccessibleStates.Invisible;
                return state;
            }
        }

        public override AccessibleObject? Navigate(AccessibleNavigation direction) => direction switch
        {
            AccessibleNavigation.Next or AccessibleNavigation.Right or AccessibleNavigation.Down => parent.GetChild(index + 1),
            AccessibleNavigation.Previous or AccessibleNavigation.Left or AccessibleNavigation.Up => parent.GetChild(index - 1),
            _ => base.Navigate(direction),
        };

        public override void DoDefaultAction()
        {
            if (!owner.Enabled || !owner.IsHandleCreated || index == owner.selected) return;
            try
            {
                owner.BeginInvoke(new Action(() => owner.Picked?.Invoke(index)));
            }
            catch (InvalidOperationException)
            {
                // The window closed between the check and the post.
            }
        }

        public override void Select(AccessibleSelection flags)
        {
            if ((flags & (AccessibleSelection.TakeSelection | AccessibleSelection.AddSelection)) != 0) DoDefaultAction();
        }
    }
}

/// <summary>Pick one of a few words: a faint track with the chosen cell raised.</summary>
sealed class Segmented : Picker
{
    public Segmented() => Font = Theme.Ui(9.75f);

    protected override RectangleF Cell(int index)
    {
        var inset = S(3);
        var width = (Width - inset * 2) / (float)Math.Max(1, items.Length);
        return new RectangleF(inset + width * index, inset, width, Height - inset * 2);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        PaintBase(g);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var track = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
        PaintUtil.Fill(g, track, S(8), Theme.SegmentFill);
        for (var i = 0; i < items.Length; i++)
        {
            var cell = Cell(i);
            var on = i == selected;
            if (on)
            {
                PaintUtil.Fill(g, cell, S(6), Enabled ? Theme.Selected : Theme.Alpha(Theme.Selected, Theme.Selected.A * 45 / 100));
                if (Enabled) PaintUtil.Stroke(g, new RectangleF(cell.X + 0.5f, cell.Y + 0.5f, cell.Width - 1, cell.Height - 1), S(6), Theme.Hairline);
            }

            var color = !Enabled ? Theme.Faint : on || i == hover ? Theme.Text : Theme.Muted;
            TextRenderer.DrawText(g, items[i], on ? Theme.Ui(Font.SizeInPoints, FontStyle.Bold) : Font, Rectangle.Round(cell), color, Line | TextFormatFlags.HorizontalCenter);
        }

        FocusRing.Paint(g, this);
    }
}

/// <summary>The sections of Preferences down its left side, as in WB Tunes: an icon and a name, with a bar beside the chosen one.</summary>
sealed class SideTabs : Picker
{
    readonly string[] glyphs;

    public SideTabs(params (string Name, string Glyph)[] tabs)
    {
        Font = Theme.Ui(9.75f);
        items = tabs.Select(tab => tab.Name).ToArray();
        glyphs = tabs.Select(tab => tab.Glyph).ToArray();
        AccessibleRole = AccessibleRole.PageTabList;
    }

    protected override bool Vertical => true;
    protected override AccessibleRole ItemRole => AccessibleRole.PageTab;
    // The ring goes around the chosen tab, not the whole list.
    protected override bool RingsWhenFocused => false;

    /// <summary>Room around the tabs for the focus ring, in logical pixels.</summary>
    public const int Edge = 3;

    protected override RectangleF Cell(int index) => new(S(Edge), S(Edge) + index * S(34), Width - S(Edge) * 2, S(32));

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        PaintBase(g);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        for (var i = 0; i < items.Length; i++)
        {
            var cell = Rectangle.Round(Cell(i));
            var on = i == selected;
            if (on || i == hover) PaintUtil.Fill(g, cell, S(7), on ? Theme.TabSelected : Theme.TabHover);
            if (on) PaintUtil.Fill(g, new RectangleF(cell.Left, cell.Top + (cell.Height - S(14)) / 2f, S(3), S(14)), S(3) / 2f, Theme.SelectionMark);
            TextRenderer.DrawText(g, glyphs[i], Theme.Glyph(10.5f), new Rectangle(cell.Left + S(10), cell.Top, S(25), cell.Height), Theme.Muted, Line | TextFormatFlags.Left);
            TextRenderer.DrawText(g, items[i], on ? Theme.Ui(Font.SizeInPoints, FontStyle.Bold) : Font,
                new Rectangle(cell.Left + S(35), cell.Top, cell.Width - S(45), cell.Height), Theme.Text, Line | TextFormatFlags.Left);
            if (on && Focused && ShowFocusCues) PaintUtil.Ring(g, cell, S(9), S(2));
        }
    }
}

/// <summary>
/// The tint colors as a row of round swatches, each drawn as the current theme shows it, with the chosen one ringed
/// and named after the row.
/// </summary>
sealed class Swatches : Picker
{
    public Swatches()
    {
        Font = Theme.Ui(9.75f);
        items = Theme.Tints.Select(tint => tint.Name).ToArray();
    }

    /// <summary>Room around the swatches for the focus ring, in logical pixels.</summary>
    public const int Edge = 4;

    /// <summary>A swatch with its ring, in logical pixels.</summary>
    public const int Diameter = 30;

    int Swatch => S(Diameter);
    // The ring goes around the chosen swatch, not the whole row.
    protected override bool RingsWhenFocused => false;

    protected override RectangleF Cell(int index) => new(S(Edge) + index * (Swatch + S(8)), (Height - Swatch) / 2f, Swatch, Swatch);

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        PaintBase(g);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        for (var i = 0; i < items.Length; i++)
        {
            var cell = Cell(i);
            var tint = Theme.Tints[i];
            var color = Theme.IsDark ? tint.Dark : tint.LightFill;
            using (var brush = new SolidBrush(color))
                g.FillEllipse(brush, RectangleF.Inflate(cell, -S(5), -S(5)));
            if (i == selected)
            {
                using var ring = new Pen(Theme.Text, S(2));
                g.DrawEllipse(ring, RectangleF.Inflate(cell, -S(1), -S(1)));
            }

            if (i == selected && Focused && ShowFocusCues)
            {
                using var focus = new Pen(Theme.AccentInk, S(2));
                g.DrawEllipse(focus, RectangleF.Inflate(cell, S(2), S(2)));
            }
        }

        var left = (int)Cell(items.Length - 1).Right + S(18);
        if (selected >= 0 && selected < items.Length)
            TextRenderer.DrawText(g, items[selected], Font, new Rectangle(left, 0, Math.Max(1, Width - left), Height), Theme.Text, Line | TextFormatFlags.Left);
    }
}

/// <summary>
/// What the theme and the tint look like, drawn small from the app's own parts: the play button, progress, the Export
/// button, a selected segment and the trim handles. Only a picture, so nothing in it can be clicked.
/// </summary>
sealed class LookPreview : GlassControl
{
    /// <summary>Its height, in logical pixels.</summary>
    public const int FullHeight = 206;

    public LookPreview()
    {
        Font = Theme.Ui(9.75f);
        TabStop = false;
        AccessibleName = "Preview";
        AccessibleRole = AccessibleRole.Graphic;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        PaintBase(g);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var frame = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
        PaintUtil.Fill(g, frame, S(10), Theme.Base);
        PaintUtil.Stroke(g, frame, S(10), Theme.Hairline);
        var left = S(15);
        var right = Width - S(15);
        var strong = Theme.Ui(Font.SizeInPoints, FontStyle.Bold);
        TextRenderer.DrawText(g, "Preview", Theme.Ui(9, FontStyle.Bold), new Rectangle(left, S(15), right - left, S(16)), Theme.Faint, Line | TextFormatFlags.Left);

        // Playing and exporting.
        var top = S(43);
        var play = new Rectangle(left, top + S(4), S(42), S(32));
        PaintUtil.Fill(g, play, S(8), Theme.Accent);
        Icons.Draw(g, Icon.Play, new RectangleF(play.X + (play.Width - S(16)) / 2f, play.Y + (play.Height - S(16)) / 2f, S(16), S(16)), Theme.OnAccent);
        const string action = "Export";
        var export = new Rectangle(right - TextWidth(action, strong) - S(14) * 2, top + S(4), TextWidth(action, strong) + S(14) * 2, S(32));
        PaintUtil.Fill(g, export, S(8), Theme.Accent);
        TextRenderer.DrawText(g, action, strong, export, Theme.OnAccent, Line | TextFormatFlags.HorizontalCenter);
        var bar = new Rectangle(play.Right + S(12), top, export.Left - S(12) - play.Right - S(12), S(40));
        PaintUtil.Panel(g, bar, S(12));
        const string name = "holiday.mp4", detail = "  ·  00:20:00";
        var nameWidth = TextWidth(name, strong);
        var textLeft = bar.Left + (bar.Width - nameWidth - TextWidth(detail, Font)) / 2;
        TextRenderer.DrawText(g, name, strong, new Rectangle(textLeft, bar.Top, nameWidth, bar.Height), Theme.Text, Line);
        TextRenderer.DrawText(g, detail, Font, new Rectangle(textLeft + nameWidth, bar.Top, bar.Right - textLeft - nameWidth, bar.Height), Theme.Muted, Line);
        PaintUtil.Fill(g, new RectangleF(bar.Left + S(12), bar.Bottom - S(3), S(110), S(2)), S(1), Theme.AccentInk);

        // The segments, with the first one selected.
        top += S(40) + S(12);
        var list = new Rectangle(left, top, S(190), S(96));
        for (var i = 0; i < 2; i++)
        {
            var row = new Rectangle(list.Left, list.Top + i * S(50), list.Width, S(46));
            if (i == 0)
            {
                var edge = new RectangleF(row.X + 0.5f, row.Y + 0.5f, row.Width - 1, row.Height - 1);
                PaintUtil.Fill(g, edge, S(10), Theme.RowSelected);
                PaintUtil.Stroke(g, edge, S(10), Theme.AccentInk);
            }

            var badge = new Rectangle(row.Left + S(10), row.Top + S(12), S(22), S(22));
            using (var fill = new SolidBrush(i == 0 ? Theme.Accent : Theme.Track)) g.FillEllipse(fill, badge);
            TextRenderer.DrawText(g, (i + 1).ToString(), Theme.Ui(8.5f, FontStyle.Bold), badge, i == 0 ? Theme.OnAccent : Theme.Text, Line | TextFormatFlags.HorizontalCenter);
            TextRenderer.DrawText(g, i == 0 ? "00:04:00 → 00:11:00" : "00:14:00 → 00:18:00", Theme.Mono(9), new Rectangle(badge.Right + S(10), row.Top, row.Right - badge.Right - S(14), row.Height),
                Theme.Text, Line | TextFormatFlags.Left);
        }

        // The timeline: the kept part between its handles, and what is cut dimmed as on the real one.
        var panel = new Rectangle(list.Right + S(12), top, right - list.Right - S(12), S(96));
        PaintUtil.Panel(g, panel, S(12));
        var film = Rectangle.Inflate(panel, -S(14), -S(14));
        if (film.Width < S(80)) return;
        var state = g.Save();
        g.SetClip(film);
        var picture = S(74);
        for (var x = 0; x * picture < film.Width; x++)
        {
            using var shade = new SolidBrush(Frames[x % Frames.Length]);
            g.FillRectangle(shade, film.Left + x * picture, film.Top, picture, film.Height);
        }

        var handle = S(10);
        var kept = new Rectangle(film.Left + film.Width / 5, film.Top, film.Width * 7 / 20, film.Height);
        using (var dim = new SolidBrush(Color.FromArgb(150, 8, 9, 12)))
        {
            g.FillRectangle(dim, film.Left, film.Top, kept.Left - film.Left, film.Height);
            g.FillRectangle(dim, kept.Right, film.Top, film.Right - kept.Right, film.Height);
        }

        g.Restore(state);
        using (var line = new Pen(Theme.Accent, S(2))) g.DrawRectangle(line, kept.Left, kept.Top + S(1), kept.Width, kept.Height - S(2));
        using var ends = new SolidBrush(Theme.Accent);
        using var grip = new SolidBrush(Theme.OnAccent);
        foreach (var isIn in new[] { true, false })
        {
            var end = new RectangleF(isIn ? kept.Left - handle : kept.Right, kept.Top, handle, kept.Height);
            using var path = PaintUtil.RoundedSide(end, S(6), left: isIn);
            g.FillPath(ends, path);
            g.FillRectangle(grip, end.X + handle / 2f - 1, end.Top + (end.Height - S(22)) / 2f, 2, S(22));
        }
    }

    // Stand-ins for thumbnails, neutral so only the tint has color.
    static readonly Color[] Frames = [Color.FromArgb(104, 104, 110), Color.FromArgb(128, 128, 134), Color.FromArgb(92, 92, 98)];
}

/// <summary>A labeled on/off switch; the whole row is the target.</summary>
sealed class ToggleSwitch : GlassControl
{
    bool on;
    bool hover;

    public ToggleSwitch()
    {
        SetStyle(ControlStyles.Selectable, true);
        Font = Theme.Ui(9.75f);
        Cursor = Cursors.Hand;
        TabStop = true;
        AccessibleRole = AccessibleRole.CheckButton;
    }

    /// <summary>Raised when the user flips the switch; <see cref="Checked"/> is not changed for them.</summary>
    public event Action<bool>? Toggled;

    public bool Checked
    {
        get => on;
        set { on = value; Invalidate(); }
    }

    protected override AccessibleObject CreateAccessibilityInstance() => new SwitchAccessibleObject(this);

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        PaintBase(g);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var width = S(34);
        var height = S(20);
        var track = new RectangleF(Width - width - 0.5f, (Height - height) / 2f, width, height);
        TextRenderer.DrawText(g, Text, Font, new Rectangle(0, 0, Math.Max(1, (int)track.Left - S(8)), Height), Enabled ? Theme.Text : Theme.Faint, Line | TextFormatFlags.Left);
        var active = on && Enabled;
        PaintUtil.Fill(g, track, height / 2f, active ? Theme.Accent : Theme.Track);
        if (!active) PaintUtil.Stroke(g, track, height / 2f, hover && Enabled ? Theme.BorderHover : Theme.Outline);
        var knob = S(12);
        var inset = (height - knob) / 2f;
        using var brush = new SolidBrush(active ? Theme.OnAccent : Enabled ? Theme.Muted : Theme.Faint);
        g.FillEllipse(brush, on ? track.Right - inset - knob : track.Left + inset, track.Top + inset, knob, knob);
        FocusRing.Paint(g, this);
    }

    protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (e.Button == MouseButtons.Left && Enabled) Toggled?.Invoke(!on);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode is Keys.Space or Keys.Enter)
        {
            Toggled?.Invoke(!on);
            e.Handled = true;
            return;
        }

        base.OnKeyDown(e);
    }

    sealed class SwitchAccessibleObject : ControlAccessibleObject
    {
        readonly ToggleSwitch owner;

        public SwitchAccessibleObject(ToggleSwitch owner) : base(owner) => this.owner = owner;

        public override AccessibleRole Role => AccessibleRole.CheckButton;
        public override string Name => owner.AccessibleName ?? owner.Text;
        public override string DefaultAction => owner.Checked ? "Turn off" : "Turn on";

        public override AccessibleStates State
        {
            get
            {
                var state = AccessibleStates.Focusable;
                if (owner.Focused) state |= AccessibleStates.Focused;
                if (owner.Checked) state |= AccessibleStates.Checked;
                if (!owner.Enabled) state |= AccessibleStates.Unavailable;
                if (!owner.Visible) state |= AccessibleStates.Invisible;
                return state;
            }
        }

        public override void DoDefaultAction()
        {
            if (!owner.Enabled || !owner.IsHandleCreated) return;
            try
            {
                owner.BeginInvoke(new Action(() => owner.Toggled?.Invoke(!owner.Checked)));
            }
            catch (InvalidOperationException)
            {
                // The window closed between the check and the post.
            }
        }
    }
}

/// <summary>A text box in a rounded field; the border takes the accent while it has focus.</summary>
sealed class DarkField : GlassControl
{
    public TextBox Box { get; }

    /// <param name="box">The text box to put in the field, when it is not a plain one for timecodes.</param>
    public DarkField(TextBox? box = null)
    {
        Box = box ?? new TextBox { Font = Theme.Mono(10) };
        Box.BorderStyle = BorderStyle.None;
        Box.BackColor = Theme.Field;
        Box.ForeColor = Theme.Text;
        Box.GotFocus += (_, _) => { Box.BackColor = Theme.FieldFocused; Invalidate(); Box.SelectAll(); };
        Box.LostFocus += (_, _) => { Box.BackColor = Theme.Field; Invalidate(); };
        Controls.Add(Box);
    }

    protected override void OnLayout(LayoutEventArgs levent)
    {
        base.OnLayout(levent);
        var y = Math.Max(1, (ClientSize.Height - Box.PreferredHeight) / 2);
        Box.SetBounds(S(9), y, Math.Max(10, ClientSize.Width - S(18)), Box.PreferredHeight);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        PaintBase(g);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var rect = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
        PaintUtil.Fill(g, rect, S(7), Box.BackColor);
        PaintUtil.Stroke(g, rect, S(7), Box.Focused ? Theme.AccentInk : Theme.FieldBorder);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        Box.Focus();
    }
}

/// <summary>The empty window: a glass card that takes a dropped video or opens the file picker.</summary>
sealed class DropPrompt : GlassControl
{
    public GlassButton Open { get; }
    public event EventHandler? OpenRequested;

    public DropPrompt()
    {
        AccessibleName = "Drop a video to trim";
        Cursor = Cursors.Hand;
        Open = new GlassButton { Text = "Open a video", Kind = ButtonKind.Primary, AccessibleName = "Open a video", OnPanel = true };
        Open.Click += (_, _) => OpenRequested?.Invoke(this, EventArgs.Empty);
        Controls.Add(Open);
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        if (e.Button == MouseButtons.Left)
            OpenRequested?.Invoke(this, EventArgs.Empty);
    }

    protected override void OnLayout(LayoutEventArgs levent)
    {
        base.OnLayout(levent);
        Open.SetBounds(Math.Max(0, (ClientSize.Width - Open.PreferredWidth()) / 2), BlockTop() + S(84), Open.PreferredWidth(), S(32));
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        PaintBase(g);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        if (ClientSize.Width < 20 || ClientSize.Height < 20) return;
        PaintUtil.Panel(g, ClientRectangle, S(12));
        var top = BlockTop();
        TextRenderer.DrawText(g, "Drop a video to trim", Theme.Ui(20, FontStyle.Bold), new Rectangle(0, top, ClientSize.Width, S(36)), Theme.Text,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        TextRenderer.DrawText(g, "mkv, mp4, mov, avi, webm, ts, m2ts, wmv", Theme.Ui(10), new Rectangle(S(8), top + S(40), ClientSize.Width - S(16), S(24)), Theme.Muted,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        FocusRing.Paint(g, this);
    }

    int BlockTop() => Math.Max(S(16), (ClientSize.Height - S(132)) / 2);

    public static IReadOnlyList<string> SelfCheck()
    {
        var errors = new List<string>();
        using var prompt = new DropPrompt();
        var opened = 0;
        prompt.OpenRequested += (_, _) => opened++;
        // A file dialog can return a mouse release to the window beneath it, without a matching press.
        prompt.OnMouseUp(new MouseEventArgs(MouseButtons.Left, 1, 20, 20, 0));
        if (opened != 0) errors.Add("an unmatched mouse release must not open a second file picker");
        opened = 0;
        prompt.Open.PerformClick();
        if (opened != 1) errors.Add("the explicit Open button opens one file picker");
        return errors;
    }
}

enum StatusKind { Info, Busy, Good, Error }

/// <summary>
/// The title bar, in two rows. The first has the app's icon and name, what is open, Open, Preferences and the window
/// buttons, and drags the window by everything but its buttons. The second has the menus. Work status lives below the
/// timeline.
/// </summary>
sealed class TopBar : GlassControl
{
    const string MinimizeGlyph = "\uE921", MaximizeGlyph = "\uE922", RestoreGlyph = "\uE923", CloseGlyph = "\uE8BB", GearGlyph = "\uE713";

    public MenuBar Menu { get; }
    public ToolStripMenuItem FileMenu { get; }
    public ToolStripMenuItem EditMenu { get; }
    public ToolStripMenuItem HelpMenu { get; }
    /// <summary>A dot on Help: an update is waiting there.</summary>
    public bool HelpDot { get; set; }
    public Wordmark Wordmark { get; }
    /// <summary>The open project and video; empty when nothing is open.</summary>
    public GlassLabel FileName { get; }
    public GlassLabel Meta { get; }
    public GlassButton Open { get; }
    public GlassButton Preferences { get; }
    public GlassButton Minimize { get; }
    public GlassButton Maximize { get; }
    public GlassButton Close { get; }

    /// <summary>The first row's height, the part that drags the window.</summary>
    public int DragHeight => S(40);
    public int FullHeight => DragHeight + S(32);

    public TopBar()
    {
        Wordmark = new Wordmark("Video", "Trimmer");
        FileName = new GlassLabel { ForeColor = Theme.Faint, Font = Theme.Bar() };
        Meta = new GlassLabel { ForeColor = Theme.Faint, Font = Theme.Bar(9) };
        Open = new GlassButton { Text = "Open", AccessibleName = "Open a video" };
        Preferences = new GlassButton { Kind = ButtonKind.Quiet, Glyph = GearGlyph, Font = Theme.Glyph(10.5f), AccessibleName = "Preferences" };
        FileMenu = Menus.Top("&File");
        EditMenu = Menus.Top("&Edit");
        HelpMenu = Menus.Top("&Help");
        HelpMenu.Paint += (_, e) =>
        {
            if (!HelpDot) return;
            using var dot = new SolidBrush(Theme.Accent);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            e.Graphics.FillEllipse(dot, HelpMenu.Width - S(8), S(4), S(6), S(6));
        };
        Menu = new MenuBar(FileMenu, EditMenu, HelpMenu);
        Minimize = Caption(MinimizeGlyph, "Minimize");
        Maximize = Caption(MaximizeGlyph, "Maximize");
        Maximize.PartOfCaption = true;
        Close = Caption(CloseGlyph, "Close");
        Close.HoverFill = Color.FromArgb(196, 43, 28);
        Controls.AddRange([Menu, Wordmark, FileName, Meta, Open, Preferences, Minimize, Maximize, Close]);
        PartOfCaption = true;
        foreach (var label in new[] { FileName, Meta })
            WindowChrome.ActAsCaption(label);
        foreach (var control in new GlassControl[] { FileName, Meta, Open, Preferences, Minimize, Close })
            control.SharesTopEdge = true;
    }

    static GlassButton Caption(string glyph, string name) =>
        new() { Kind = ButtonKind.Quiet, Glyph = glyph, Square = true, Font = Theme.Glyph(7.5f), AccessibleName = name, TabStop = false };

    Bitmap? mark;

    /// <summary>The app icon, from the frame of the .ico nearest the size it is drawn at, so it matches the taskbar.</summary>
    static Bitmap AppMark(int size)
    {
        using var stream = typeof(TopBar).Assembly.GetManifestResourceStream("VideoTrimmer.ico")!;
        using var icon = new System.Drawing.Icon(stream, size, size);
        using var frame = icon.ToBitmap();
        if (frame.Width == size) return new Bitmap(frame);
        var scaled = new Bitmap(size, size);
        using var g = Graphics.FromImage(scaled);
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.DrawImage(frame, 0, 0, size, size);
        return scaled;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) mark?.Dispose();
        base.Dispose(disposing);
    }

    public void SetMaximized(bool maximized)
    {
        Maximize.Glyph = maximized ? RestoreGlyph : MaximizeGlyph;
        Maximize.AccessibleName = maximized ? "Restore down" : "Maximize";
        Maximize.Invalidate();
    }

    protected override void OnLayout(LayoutEventArgs levent)
    {
        base.OnLayout(levent);
        var row = DragHeight;
        int Middle(int height) => (row - height) / 2;
        var caption = S(46);
        Close.SetBounds(ClientSize.Width - caption, 0, caption, row);
        Maximize.SetBounds(Close.Left - caption, 0, caption, row);
        Minimize.SetBounds(Maximize.Left - caption, 0, caption, row);
        Preferences.SetBounds(Minimize.Left - S(6) - S(36), Middle(S(32)), S(36), S(32));
        var openWidth = Open.PreferredWidth();
        Open.SetBounds(Preferences.Left - S(8) - openWidth, Middle(S(28)), openWidth, S(28));

        Wordmark.SetBounds(S(14) + S(20) + S(8), Middle(S(21)), Wordmark.PreferredWidth(), S(21));
        var left = Wordmark.Right + S(8);
        var room = Math.Max(S(40), Open.Left - S(12) - left);
        var nameWidth = FileName.Text.Length == 0 ? 0 : Math.Min(FileName.MeasureWidth() + S(2), Meta.Text.Length > 0 ? room * 60 / 100 : room);
        FileName.SetBounds(left, 0, nameWidth, row);
        Meta.SetBounds(FileName.Right + S(12), 0, Math.Max(0, left + room - FileName.Right - S(12)), row);

        // The menu bar is larger than its menus by the focus ring's width, on every side.
        var ring = S(2);
        Menu.SetBounds(S(10) - ring, row - ring, Menu.Arrange(ring), S(26) + ring * 2);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        PaintBase(g);
        var size = S(20);
        if (mark?.Width != size)
        {
            mark?.Dispose();
            mark = AppMark(size);
        }
        g.DrawImage(mark, S(14), (DragHeight - size) / 2, size, size);
        FocusRing.Paint(g, this);
    }
}

/// <summary>The app's name on a dark chip, its second half bold in the accent.</summary>
sealed class Wordmark : GlassControl
{
    readonly string first;
    readonly string second;

    public Wordmark(string first, string second)
    {
        (this.first, this.second) = (first, second);
        Font = Theme.Bar(style: FontStyle.Bold);
        TabStop = false;
        AccessibleRole = AccessibleRole.StaticText;
        AccessibleName = first + second;
        PartOfCaption = true;
    }

    Font LightFont => Theme.BarLight(Font.SizeInPoints);

    public int PreferredWidth() => S(8) * 2 + TextWidth(first, LightFont) + TextWidth(second, Font);

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        PaintBase(g);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.Half;
        PaintUtil.Fill(g, ClientRectangle, S(6), Theme.NameChip);
        const TextFormatFlags flags = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter;
        var line = new Rectangle(S(8), S(1), TextWidth(first, LightFont), S(18));
        TextRenderer.DrawText(g, first, LightFont, line, Theme.NameText, flags);
        line = new Rectangle(line.Right, line.Top, Width - line.Right, line.Height);
        TextRenderer.DrawText(g, second, Font, line, Theme.NameAccent, flags);
    }
}

/// <summary>A click on a segment row, with the Ctrl and Shift state that decides how it selects.</summary>
readonly record struct SegmentClick(int Index, Keys Modifiers);

/// <summary>
/// Every kept segment as a row: number, in → out, length, and where it lands in the export.
/// Click a row to edit that segment; Ctrl+click and Shift+click pick several for export. Its × removes it.
/// Scrolls with the mouse wheel.
/// </summary>
sealed class SegmentList : GlassControl
{
    IReadOnlyList<Segment> segments = [];
    IReadOnlySet<int> picked = new HashSet<int>();
    int active;
    double fps = 30;
    int scroll;
    int hover = -1;
    bool hoverClose;

    public event EventHandler<SegmentClick>? SelectRequested;
    public event EventHandler<int>? RemoveRequested;

    public SegmentList()
    {
        AccessibleName = "Segments";
        AccessibleRole = AccessibleRole.List;
    }

    int RowHeight => S(46);
    int Gap => S(4);
    int Stride => RowHeight + Gap;
    int MaxScroll => Math.Max(0, segments.Count * Stride - Gap - ClientSize.Height);

    /// <param name="pickedIndices">Rows picked for export besides the active one; empty when only one is selected.</param>
    public void SetSegments(IReadOnlyList<Segment> all, int activeIndex, double framesPerSecond, IReadOnlySet<int> pickedIndices)
    {
        var activeMoved = activeIndex != active || all.Count != segments.Count;
        segments = all;
        active = activeIndex;
        fps = framesPerSecond;
        picked = pickedIndices;
        if (activeMoved) ScrollIntoView(active);
        scroll = Math.Clamp(scroll, 0, MaxScroll);
        AccessibleDescription = picked.Count > 0
            ? $"{all.Count} segments. {picked.Count + 1} are selected for export; segment {active + 1} is being edited."
            : $"{all.Count} segments. Segment {active + 1} is selected.";
        Invalidate();
    }

    void ScrollIntoView(int index)
    {
        var top = index * Stride;
        if (top < scroll) scroll = top;
        else if (top + RowHeight > scroll + ClientSize.Height) scroll = top + RowHeight - ClientSize.Height;
    }

    Rectangle RowRect(int index) => new(0, index * Stride - scroll, ClientSize.Width - (MaxScroll > 0 ? S(8) : 0), RowHeight);

    Rectangle CloseRect(Rectangle row) => new(row.Right - S(34), row.Top, S(30), row.Height);

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        PaintBase(g);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var normalized = CutList.Normalize(segments, long.MaxValue);
        for (var i = 0; i < segments.Count; i++)
        {
            var row = RowRect(i);
            if (row.Bottom < 0 || row.Top > ClientSize.Height) continue;
            DrawRow(g, i, row, normalized);
        }

        if (MaxScroll > 0)
        {
            // A thin scroll thumb on the right edge.
            var track = ClientSize.Height;
            var thumb = Math.Max(S(24), track * track / (MaxScroll + track));
            var top = (int)((track - thumb) * (scroll / (double)MaxScroll));
            PaintUtil.Fill(g, new RectangleF(ClientSize.Width - S(3), top, S(3), thumb), S(2), Theme.ScrollThumb);
        }
    }

    void DrawRow(Graphics g, int index, Rectangle row, IReadOnlyList<Segment> normalized)
    {
        var segment = segments[index];
        var selected = index == active;
        var multi = picked.Count > 0;
        var inPick = multi && (selected || picked.Contains(index));
        var hovered = index == hover;
        var rect = new RectangleF(row.X + 0.5f, row.Y + 0.5f, row.Width - 1, row.Height - 1);
        // The selected row is the only filled one, so it reads at a glance; the others are bare until hovered.
        if (selected)
        {
            PaintUtil.Fill(g, rect, S(10), Theme.RowSelected);
            PaintUtil.Stroke(g, rect, S(10), Theme.AccentInk);
        }
        else if (inPick)
        {
            PaintUtil.Fill(g, rect, S(10), Theme.Alpha(Theme.Accent, 24));
            PaintUtil.Stroke(g, rect, S(10), Theme.Alpha(Theme.AccentInk, 140));
        }
        else if (hovered)
        {
            PaintUtil.Fill(g, rect, S(10), Theme.ControlFill);
        }

        // Picked rows show a check instead of their number, so the export choice reads at a glance.
        var badgeSize = S(22);
        var badge = new Rectangle(row.Left + S(10), row.Top + (row.Height - badgeSize) / 2, badgeSize, badgeSize);
        var marked = selected || inPick;
        using (var badgeBrush = new SolidBrush(marked ? Theme.Accent : Theme.Track))
            g.FillEllipse(badgeBrush, badge);
        if (inPick)
            Icons.Draw(g, Icon.Check, RectangleF.Inflate(badge, -S(5), -S(5)), Theme.OnAccent, 3.2f);
        else
            TextRenderer.DrawText(g, (index + 1).ToString(), Theme.Ui(8.5f, FontStyle.Bold), badge, marked ? Theme.OnAccent : Theme.Text,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

        var textLeft = badge.Right + S(10);
        var close = segments.Count > 1 ? CloseRect(row) : Rectangle.Empty;
        var textRight = (close.IsEmpty ? row.Right : close.Left) - S(4);
        var half = row.Height / 2;
        var times = new Rectangle(textLeft, row.Top + S(5), textRight - textLeft, half - S(3));
        TextRenderer.DrawText(g, $"{TimeMath.Format(segment.In, fps)} → {TimeMath.Format(segment.Out, fps)}", Theme.Mono(9), times, Theme.Text, Line | TextFormatFlags.Left);
        var at = CutList.EditedFrame(normalized, segment.In);
        var info = new Rectangle(textLeft, row.Top + half, textRight - textLeft, half - S(5));
        TextRenderer.DrawText(g, $"{TimeMath.Format(segment.Length, fps)} long  ·  at {TimeMath.Format(at, fps)} in export", Theme.Ui(8.5f), info,
            selected ? Theme.Text : Theme.Muted, Line | TextFormatFlags.Left);

        if (!close.IsEmpty && (hovered || selected))
        {
            var size = S(12);
            Icons.Draw(g, Icon.Close, new RectangleF(close.Left + (close.Width - size) / 2f, close.Top + (close.Height - size) / 2f, size, size),
                hovered && hoverClose ? Theme.Caution : Theme.Muted, 2.4f);
        }
    }

    (int Index, bool Close) HitAt(Point point)
    {
        for (var i = 0; i < segments.Count; i++)
        {
            var row = RowRect(i);
            if (!row.Contains(point)) continue;
            return (i, segments.Count > 1 && CloseRect(row).Contains(point));
        }

        return (-1, false);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var (index, close) = HitAt(e.Location);
        Cursor = index >= 0 ? Cursors.Hand : Cursors.Default;
        if (index == hover && close == hoverClose) return;
        hover = index;
        hoverClose = close;
        Invalidate();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        hover = -1;
        Invalidate();
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (e.Button != MouseButtons.Left) return;
        var (index, close) = HitAt(e.Location);
        if (index < 0) return;
        if (close) RemoveRequested?.Invoke(this, index);
        else SelectRequested?.Invoke(this, new SegmentClick(index, ModifierKeys & (Keys.Control | Keys.Shift)));
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        var next = Math.Clamp(scroll - Math.Sign(e.Delta) * Stride, 0, MaxScroll);
        if (next == scroll) return;
        scroll = next;
        Invalidate();
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        scroll = Math.Clamp(scroll, 0, MaxScroll);
    }
}

/// <summary>In and out of the selected segment: set at the playhead, type a timecode or frame, or nudge a frame.</summary>
sealed class SegmentEditor : GlassControl
{
    public GlassButton SetIn { get; }
    public GlassButton SetOut { get; }
    public DarkField InTime { get; }
    public DarkField InFrame { get; }
    public DarkField OutTime { get; }
    public DarkField OutFrame { get; }
    public GlassButton InEarlier { get; }
    public GlassButton InLater { get; }
    public GlassButton OutEarlier { get; }
    public GlassButton OutLater { get; }

    public SegmentEditor()
    {
        OnPanel = true;
        SetIn = new GlassButton { Text = "In", AccessibleName = "Set in point", OnPanel = true };
        SetOut = new GlassButton { Text = "Out", AccessibleName = "Set out point", OnPanel = true };
        InTime = Field("In timecode");
        InFrame = Field("In frame");
        OutTime = Field("Out timecode");
        OutFrame = Field("Out frame");
        InEarlier = Nudge(Icon.Minus, "Move in point one frame earlier");
        InLater = Nudge(Icon.Plus, "Move in point one frame later");
        OutEarlier = Nudge(Icon.Minus, "Move out point one frame earlier");
        OutLater = Nudge(Icon.Plus, "Move out point one frame later");
        Controls.AddRange([SetIn, InTime, InFrame, InEarlier, InLater, SetOut, OutTime, OutFrame, OutEarlier, OutLater]);
    }

    public int MeasureHeight() => S(32) * 2 + S(6);

    protected override void OnPaint(PaintEventArgs e)
    {
        PaintBase(e.Graphics);
        FocusRing.Paint(e.Graphics, this);
    }

    protected override void OnLayout(LayoutEventArgs levent)
    {
        base.OnLayout(levent);
        var rowHeight = S(32);
        LayoutEdge(0, rowHeight, SetIn, InTime, InFrame, InEarlier, InLater);
        LayoutEdge(rowHeight + S(6), rowHeight, SetOut, OutTime, OutFrame, OutEarlier, OutLater);
    }

    void LayoutEdge(int y, int height, GlassButton edge, DarkField time, DarkField frame, GlassButton earlier, GlassButton later)
    {
        var gap = S(6);
        var nudge = S(32);
        later.SetBounds(ClientSize.Width - nudge, y, nudge, height);
        earlier.SetBounds(later.Left - S(4) - nudge, y, nudge, height);
        edge.SetBounds(0, y, S(52), height);
        frame.SetBounds(earlier.Left - gap - S(72), y, S(72), height);
        time.SetBounds(edge.Right + gap, y, Math.Max(40, frame.Left - gap - edge.Right - gap), height);
    }

    static DarkField Field(string name)
    {
        var field = new DarkField { OnPanel = true };
        field.Box.AccessibleName = name;
        return field;
    }

    static GlassButton Nudge(Icon icon, string name) => new() { Kind = ButtonKind.Quiet, Icon = icon, ForeColor = Theme.Muted, AccessibleName = name, OnPanel = true };
}

/// <summary>
/// Fast copy or exact frames, the exact-mode options, the output format, a one-line explanation and the Export button.
/// Each option is a row: a muted label on the left, its control on the right.
/// </summary>
sealed class ExportBar : GlassControl
{
    public Segmented Mode { get; }
    public Segmented Quality { get; }
    public GlassLabel AudioOutput { get; }
    public GlassButton OutputSize { get; }
    public GlassButton Subtitles { get; }
    public GlassButton Format { get; }
    public GlassButton Export { get; }
    public GlassButton Cancel { get; }
    public GlassLabel Explanation { get; }

    static readonly ExactQuality[] Qualities = [ExactQuality.High, ExactQuality.Balanced, ExactQuality.Small];

    readonly List<(string Label, Rectangle Row)> rows = new();
    bool exactMode;
    ExactQuality quality = ExactExportOptions.Default.Quality;
    ExportSize outputSize;
    VideoColor color;
    IReadOnlyList<SubtitleTrack> subtitleTracks = [];
    SubtitleTrack? burn;
    OutputFormat format;
    string sourceExtension = "";
    string videoCodec = "";
    int segments = 1;
    bool busy;
    bool ready;

    public ExportBar()
    {
        OnPanel = true;
        Mode = new Segmented { Items = [ExportModeCopy.FastTitle, ExportModeCopy.ExactTitle], AccessibleName = "Export mode", OnPanel = true };
        Quality = new Segmented { Items = Qualities.Select(ExactExportPresets.Title).ToArray(), AccessibleName = "Quality", Visible = false, OnPanel = true };
        AudioOutput = new GlassLabel { Text = "Stereo AAC · 192 kbps", AccessibleName = "Audio output: stereo AAC, 192 kbps", OnPanel = true };
        OutputSize = new GlassButton { AlignLeft = true, Chevron = true, AccessibleName = "Output size", Visible = false, OnPanel = true };
        Subtitles = new GlassButton { AlignLeft = true, Chevron = true, AccessibleName = "Burn in subtitles", Visible = false, OnPanel = true };
        Format = new GlassButton { AlignLeft = true, Chevron = true, AccessibleName = "Output format", OnPanel = true };
        Export = new GlassButton { Text = "Export…", Kind = ButtonKind.Primary, AccessibleName = "Export", Enabled = false, OnPanel = true };
        Cancel = new GlassButton { Text = "Cancel", AccessibleName = "Cancel export", Enabled = false, Visible = false, OnPanel = true };
        Explanation = new GlassLabel { ForeColor = Theme.Muted, Font = Theme.Ui(9), Wrap = true, OnPanel = true };
        Controls.AddRange([Mode, Quality, OutputSize, AudioOutput, Subtitles, Format, Explanation, Export, Cancel]);

        Mode.Picked += index => ModePicked?.Invoke(index == 1);
        Quality.Picked += index => SetQuality(Qualities[index]);
        OutputSize.Click += (_, _) => ChooseSize();
        Subtitles.Click += (_, _) => ChooseSubtitles();
        Format.Click += (_, _) => ChooseFormat();

        SetMode(false);
    }

    /// <summary>The user picked Fast copy (false) or Exact frames (true).</summary>
    public event Action<bool>? ModePicked;

    /// <summary>An option changed in a way that can change this bar's height.</summary>
    public event EventHandler? OptionsChanged;

    public ExactExportOptions ExactOptions => new(quality, burn, color, Size: outputSize);

    public OutputFormat OutputFormat => format;

    bool HasSubtitles => subtitleTracks.Count > 0;

    public void SetMode(bool exact)
    {
        exact |= color.IsHdr || outputSize != ExportSize.Source;
        exactMode = exact;
        Mode.SelectedIndex = exact ? 1 : 0;
        Quality.Visible = exact;
        OutputSize.Visible = exact;
        Subtitles.Visible = exact && HasSubtitles;
        Sync();
        PerformLayout();
        Invalidate();
    }

    /// <summary>While an export runs, the options lock and Cancel shows beside the progress.</summary>
    public void SetBusy(bool value)
    {
        busy = value;
        Mode.Enabled = !value && !color.IsHdr && outputSize == ExportSize.Source;
        Format.Enabled = !value;
        Cancel.Enabled = value;
        Cancel.Visible = value;
        Sync();
        PerformLayout();
    }

    /// <summary>A new video starts with nothing burned in and its own container as the format's reference.</summary>
    public void SetSource(string extension, MediaInfo media)
    {
        color = media.Color;
        Mode.Enabled = !busy && !color.IsHdr && outputSize == ExportSize.Source;
        sourceExtension = extension;
        subtitleTracks = media.Subtitles;
        videoCodec = media.VideoCodec;
        burn = null;
        ready = true;
        SetMode(exactMode);
        OptionsChanged?.Invoke(this, EventArgs.Empty);
    }

    public void SetSegmentCount(int count)
    {
        if (segments == count) return;
        segments = count;
        Sync();
    }

    const int RowHeight = 32;
    const int RowGap = 6;

    public int MeasureHeight(int width)
    {
        var height = S(RowHeight) + S(8);
        var optionRows = 2 + (exactMode ? 2 + (HasSubtitles ? 1 : 0) : 0);
        height += optionRows * S(RowHeight) + (optionRows - 1) * S(RowGap);
        height += S(10) + Explanation.MeasureHeight(width) + S(12) + S(RowHeight);
        return height;
    }

    void SetQuality(ExactQuality value)
    {
        if (!exactMode || quality == value) return;
        quality = value;
        Sync();
    }

    void ChooseSize()
    {
        var menu = Menus.Create();
        menu.Items.Add(Menus.Item("Source resolution", outputSize == ExportSize.Source, () => SetOutputSize(ExportSize.Source)));
        menu.Items.Add(Menus.Item("Up to 1080p (faster)", outputSize == ExportSize.Hd1080, () => SetOutputSize(ExportSize.Hd1080)));
        Menus.ShowBelow(menu, OutputSize);
    }

    internal void SetOutputSize(ExportSize value)
    {
        outputSize = value;
        Mode.Enabled = !busy && !color.IsHdr && value == ExportSize.Source;
        Sync();
        OptionsChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>One track toggles on and off; several open a menu to pick which one.</summary>
    void ChooseSubtitles()
    {
        if (!exactMode || !HasSubtitles) return;
        if (subtitleTracks.Count == 1)
        {
            SetBurn(burn is null ? subtitleTracks[0] : null);
            return;
        }

        var menu = Menus.Create();
        menu.Items.Add(Menus.Item("Don't burn in", burn is null, () => SetBurn(null)));
        foreach (var track in subtitleTracks)
            menu.Items.Add(Menus.Item(track.Label, burn == track, () => SetBurn(track)));
        Menus.ShowBelow(menu, Subtitles);
    }

    void ChooseFormat()
    {
        var menu = Menus.Create();
        foreach (var option in OutputFormats.All)
        {
            var text = option == OutputFormat.Source ? $"Same as source ({OutputFormats.Label(sourceExtension)})" : OutputFormats.Name(option);
            menu.Items.Add(Menus.Item(text, format == option, () => SetFormat(option)));
        }

        Menus.ShowBelow(menu, Format);
    }

    void SetFormat(OutputFormat value)
    {
        if (format == value) return;
        format = value;
        Sync();
        OptionsChanged?.Invoke(this, EventArgs.Empty);
    }

    void SetBurn(SubtitleTrack? value)
    {
        if (burn == value) return;
        burn = value;
        Sync();
        OptionsChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>True when the export goes into a different container from the source's.</summary>
    public bool Converts => format != OutputFormat.Source
        && !OutputFormats.Extension(format, sourceExtension).Equals(sourceExtension, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Video codecs that cannot be copied into the selected container. Audio always becomes stereo AAC.
    /// Export stays off while any are listed,
    /// since FFmpeg would fail on them partway in.
    /// </summary>
    IReadOnlyList<string> Misfits()
    {
        if (!Converts) return [];
        var target = OutputFormats.Extension(format, sourceExtension);
        if (!exactMode) return OutputFormats.Misfits(target, videoCodec, []);
        return [];
    }

    void Sync()
    {
        Quality.SelectedIndex = Array.IndexOf(Qualities, quality);
        Quality.Enabled = !busy;
        OutputSize.Enabled = !busy;
        OutputSize.Text = outputSize == ExportSize.Source ? "Source resolution" : "Up to 1080p";
        OutputSize.AccessibleDescription = outputSize == ExportSize.Source ? "Keeps the source dimensions." : "Fits within 1920 by 1080 without enlarging smaller videos. Faster, with smaller files.";
        OutputSize.Invalidate();
        Subtitles.Enabled = !busy;
        Subtitles.Text = burn is { } track ? track.Label : "Off";
        Subtitles.AccessibleDescription = ExactExportPresets.SubtitleHint(burn);
        Subtitles.Invalidate();
        Format.Text = format == OutputFormat.Source ? "Same as source" : OutputFormats.Name(format);
        Format.Detail = sourceExtension.Length == 0 ? ""
            : format == OutputFormat.Source ? OutputFormats.Label(sourceExtension)
            : Converts ? "source is " + OutputFormats.Label(sourceExtension) : "same as source";
        Format.Invalidate();
        var misfits = Misfits();
        Export.Enabled = ready && !busy && misfits.Count == 0;
        // Picture subtitles go only when nothing is burned in: a burned-in export carries no subtitle streams anyway.
        var dropsPictures = Converts && OutputFormats.IsMp4Family(OutputFormats.Extension(format, sourceExtension))
            && subtitleTracks.Any(track => track.IsBitmap) && !(exactMode && burn is not null);
        var text = (color.IsHdr ? "HDR → SDR · BT.709. " : "") + ExportModeCopy.Summary(exactMode, ExactOptions, segments, Converts ? OutputFormats.Name(format) : null, misfits, dropsPictures)
            + (!exactMode && HasSubtitles && misfits.Count == 0 ? " " + ExportModeCopy.FastSubtitlesHint : "");
        if (Explanation.Text != text)
        {
            Explanation.Text = text;
            Explanation.AccessibleName = text;
            OptionsChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        PaintBase(e.Graphics);
        foreach (var (label, row) in rows)
            TextRenderer.DrawText(e.Graphics, label, Theme.Ui(9.75f), new Rectangle(0, row.Top, S(70), row.Height), Theme.Muted, Line | TextFormatFlags.Left);
        FocusRing.Paint(e.Graphics, this);
    }

    protected override void OnLayout(LayoutEventArgs levent)
    {
        base.OnLayout(levent);
        var width = ClientSize.Width;
        var labelWidth = S(74);
        var y = 0;
        Mode.SetBounds(0, y, width, S(RowHeight));
        y += S(RowHeight) + S(8);
        rows.Clear();

        void Row(string label, Control control)
        {
            var row = new Rectangle(0, y, width, S(RowHeight));
            rows.Add((label, row));
            control.SetBounds(labelWidth, y, width - labelWidth, S(RowHeight));
            y += S(RowHeight) + S(RowGap);
        }

        if (exactMode)
        {
            Row("Quality", Quality);
            Row("Size", OutputSize);
            if (HasSubtitles) Row("Subtitles", Subtitles);
        }

        Row("Audio", AudioOutput);
        Row("Format", Format);
        y += S(10) - S(RowGap);
        var explanation = Explanation.MeasureHeight(width);
        Explanation.SetBounds(0, y, width, explanation);
        y += explanation + S(12);
        var buttonHeight = S(RowHeight);
        if (Cancel.Visible)
        {
            var cancelWidth = S(92);
            Cancel.SetBounds(width - cancelWidth, y, cancelWidth, buttonHeight);
            Export.SetBounds(0, y, Math.Max(40, Cancel.Left - S(8)), buttonHeight);
        }
        else
        {
            Export.SetBounds(0, y, width, buttonHeight);
        }

        Invalidate();
    }
}

/// <summary>
/// The sidebar: one glass panel holding the segment list, the selected segment's in and out, and the export options,
/// separated by hairlines instead of being three cards.
/// </summary>
sealed class SidePanel : GlassControl
{
    public SegmentList List { get; } = new() { OnPanel = true };
    public SegmentEditor Editor { get; } = new();
    public ExportBar Export { get; } = new();
    public GlassButton Reset { get; }

    string segmentsDetail = "";
    string editorTitle = "";
    string editorDetail = "";
    Rectangle segmentsHeader;
    Rectangle editorHeader;
    Rectangle exportHeader;
    int firstDivider;
    int secondDivider;

    public SidePanel()
    {
        Reset = new GlassButton
        {
            Text = "Reset",
            Icon = Icon.Reset,
            Kind = ButtonKind.Quiet,
            Font = Theme.Ui(9),
            ForeColor = Theme.Muted,
            AccessibleName = "Keep the whole video as one segment",
            OnPanel = true,
        };
        Controls.AddRange([Reset, List, Editor, Export]);
    }

    public int Pad => S(14);
    internal bool ContentFits => List.Height >= S(46) && List.Bottom + S(6) <= editorHeader.Top;

    public static IReadOnlyList<string> SelfCheck()
    {
        using var panel = new SidePanel();
        panel.Export.SetSource(".mkv", new MediaInfo(1000, 24, 24000, true, 16 / 9d,
            [new SubtitleTrack(0, "subrip", "eng", null), new SubtitleTrack(1, "subrip", "fre", null)], "hevc", ["truehd"], new VideoColor("smpte2084", "bt2020", "bt2020nc")));
        panel.Export.SetSegmentCount(2);
        panel.SetBounds(0, 0, panel.S(352), panel.S(559));
        panel.PerformLayout();
        return panel.ContentFits ? [] : ["the HDR export options must not overlap the segment editor at the minimum window size"];
    }

    /// <summary>Muted text beside the Segments title, such as the count and kept length.</summary>
    public string SegmentsDetail
    {
        set { if (segmentsDetail == value) return; segmentsDetail = value; Invalidate(segmentsHeader); }
    }

    public string EditorTitle
    {
        set { if (editorTitle == value) return; editorTitle = value; Invalidate(editorHeader); }
    }

    public string EditorDetail
    {
        set { if (editorDetail == value) return; editorDetail = value; Invalidate(editorHeader); }
    }

    protected override void OnLayout(LayoutEventArgs levent)
    {
        base.OnLayout(levent);
        var pad = Pad;
        var inner = Math.Max(S(120), ClientSize.Width - pad * 2);
        var exportHeight = Export.MeasureHeight(inner);
        var editorHeight = Editor.MeasureHeight();
        var compact = ClientSize.Height < exportHeight + editorHeight + S(216);
        var title = S(compact ? 18 : 22);
        var gap = S(compact ? 6 : 12);
        var headerGap = S(compact ? 5 : 8);
        var resetWidth = Reset.PreferredWidth();
        Reset.SetBounds(ClientSize.Width - pad - resetWidth + S(6), pad - S(3), resetWidth, S(28));
        segmentsHeader = new Rectangle(pad, pad, Math.Max(10, Reset.Left - S(6) - pad), title);

        // The export block and the editor keep their natural heights; the list takes what is left.
        var exportTop = ClientSize.Height - pad - exportHeight;
        exportHeader = new Rectangle(pad, exportTop - headerGap - title, inner, title);
        secondDivider = exportHeader.Top - gap;
        var editorTop = secondDivider - gap - editorHeight;
        editorHeader = new Rectangle(pad, editorTop - headerGap - title, inner, title);
        firstDivider = editorHeader.Top - gap;
        var listTop = segmentsHeader.Bottom + S(compact ? 6 : 10);
        List.SetBounds(pad, listTop, inner, Math.Max(S(48), firstDivider - gap - listTop));
        Editor.SetBounds(pad, editorTop, inner, editorHeight);
        Export.SetBounds(pad, exportTop, inner, exportHeight);
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Backdrop.Paint(g, this);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        PaintUtil.Panel(g, ClientRectangle, S(12));
        Header(g, segmentsHeader, "Segments", segmentsDetail);
        Header(g, editorHeader, editorTitle, editorDetail);
        Header(g, exportHeader, "Export", "");
        using var line = new Pen(Theme.Hairline);
        g.DrawLine(line, Pad, firstDivider, ClientSize.Width - Pad, firstDivider);
        g.DrawLine(line, Pad, secondDivider, ClientSize.Width - Pad, secondDivider);
        FocusRing.Paint(g, this);
    }

    void Header(Graphics g, Rectangle rect, string title, string detail)
    {
        var font = Theme.Ui(10, FontStyle.Bold);
        TextRenderer.DrawText(g, title, font, rect, Theme.Text, Line | TextFormatFlags.Left);
        if (detail.Length == 0) return;
        var offset = TextWidth(title, font) + S(10);
        TextRenderer.DrawText(g, detail, Theme.Ui(9), new Rectangle(rect.Left + offset, rect.Top, Math.Max(1, rect.Width - offset), rect.Height), Theme.Muted, Line | TextFormatFlags.Left);
    }
}

/// <summary>
/// The dock under the preview: jump to the previous cut, play the edit, jump to the next cut, the time readout,
/// the two tools that act at the playhead (Split and New segment), and zoom.
/// </summary>
sealed class TransportBar : GlassControl
{
    public GlassButton Previous { get; }
    public GlassButton Play { get; }
    public GlassButton Next { get; }
    public GlassLabel Readout { get; }
    public GlassButton Split { get; }
    public GlassButton NewSegment { get; }
    public GlassButton ZoomOut { get; }
    public GlassButton ZoomIn { get; }
    public GlassButton Fit { get; }
    public GlassLabel ZoomLabel { get; }

    int dividerX;

    public TransportBar()
    {
        Previous = Tool(Icon.Previous, "Previous cut");
        Play = new GlassButton { Icon = Icon.Play, Kind = ButtonKind.Primary, AccessibleName = "Play the edit", TabStop = false, OnPanel = true };
        Next = Tool(Icon.Next, "Next cut");
        Readout = new GlassLabel { Font = Theme.Mono(9.5f), AccessibleName = "Position", OnPanel = true };
        Split = Tool(Icon.Split, "Split the segment at the playhead");
        Split.Text = "Split";
        Split.KeyHint = "S";
        NewSegment = Tool(Icon.Plus, "Start a new segment at the playhead");
        NewSegment.Text = "New segment";
        NewSegment.KeyHint = "N";
        ZoomOut = Tool(Icon.Minus, "Zoom out");
        ZoomIn = Tool(Icon.Plus, "Zoom in");
        Fit = Tool(Icon.None, "Fit the selection");
        Fit.Text = "Fit";
        ZoomLabel = new GlassLabel { ForeColor = Theme.Muted, Font = Theme.Ui(9), Align = ContentAlignment.MiddleCenter, AccessibleName = "Zoom", OnPanel = true };
        Controls.AddRange([Previous, Play, Next, Readout, Split, NewSegment, ZoomOut, ZoomLabel, ZoomIn, Fit]);
    }

    static GlassButton Tool(Icon icon, string name) => new()
    {
        Icon = icon,
        Kind = ButtonKind.Quiet,
        ForeColor = Theme.Muted,
        AccessibleName = name,
        TabStop = false,
        OnPanel = true,
    };

    public void SetPlaying(bool playing)
    {
        Play.Icon = playing ? Icon.Pause : Icon.Play;
        Play.AccessibleName = playing ? "Pause" : "Play the edit";
        Play.Invalidate();
    }

    protected override void OnLayout(LayoutEventArgs levent)
    {
        base.OnLayout(levent);
        var pad = S(8);
        var gap = S(4);
        var height = S(32);
        var y = (ClientSize.Height - height) / 2;
        Previous.SetBounds(pad, y, S(32), height);
        Play.SetBounds(Previous.Right + gap, y, S(42), height);
        Next.SetBounds(Play.Right + gap, y, S(32), height);

        var right = ClientSize.Width - pad;
        var fitWidth = Fit.PreferredWidth();
        Fit.SetBounds(right - fitWidth, y, fitWidth, height);
        ZoomIn.SetBounds(Fit.Left - S(32), y, S(32), height);
        ZoomLabel.SetBounds(ZoomIn.Left - S(40), y, S(40), height);
        ZoomOut.SetBounds(ZoomLabel.Left - S(32), y, S(32), height);
        dividerX = ZoomOut.Left - S(7);

        // In a narrow window the two tools drop their labels rather than squeeze the readout to nothing.
        var compact = ClientSize.Width < S(700);
        Split.Compact = compact;
        NewSegment.Compact = compact;
        // The key caps go first; the tooltips still name the keys.
        var hints = ClientSize.Width >= S(1000);
        Split.KeyHint = hints ? "S" : null;
        NewSegment.KeyHint = hints ? "N" : null;
        var newWidth = NewSegment.PreferredWidth();
        NewSegment.SetBounds(dividerX - S(7) - newWidth, y, newWidth, height);
        var splitWidth = Split.PreferredWidth();
        Split.SetBounds(NewSegment.Left - gap - splitWidth, y, splitWidth, height);
        Readout.SetBounds(Next.Right + S(12), y, Math.Max(0, Split.Left - S(12) - Next.Right - S(12)), height);
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Backdrop.Paint(g, this);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        PaintUtil.Panel(g, ClientRectangle, S(12));
        using var line = new Pen(Theme.Hairline);
        g.DrawLine(line, dividerX, (ClientSize.Height - S(22)) / 2, dividerX, (ClientSize.Height + S(22)) / 2);
    }
}

/// <summary>
/// The menus' names in the top bar: plain text on the glass, with Alt, F10 and the underlined letters to reach them. The
/// one the keyboard is on gets the focus ring, which exactly fills the gaps between them, so it is drawn over them all.
/// </summary>
sealed class MenuBar : MenuStrip
{
    bool active;
    bool byKeyboard;
    ToolStripItem? ringed;
    Point pointer;

    public MenuBar(params ToolStripMenuItem[] menus)
    {
        Renderer = new Menus.BarRenderer();
        BackColor = Color.Transparent;
        Font = Theme.Bar();
        GripStyle = ToolStripGripStyle.Hidden;
        AutoSize = false;
        Dock = DockStyle.None;
        CanOverflow = false;
        Stretch = false;
        AccessibleName = "Menu bar";
        Items.AddRange(menus);
    }

    /// <summary>The menu that shows the focus ring. An open one doesn't: the keyboard is in its list.</summary>
    public ToolStripItem? Ringed => active && byKeyboard ? Items.Cast<ToolStripItem>().FirstOrDefault(item => item.Selected && !item.Pressed) : null;

    /// <summary>Sizes the menus for the display scale, with room for the ring around them, and returns the bar's width.</summary>
    public int Arrange(int ring)
    {
        Padding = new Padding(ring);
        var gap = LogicalToDeviceUnits(2);
        var width = ring * 2 - gap;
        foreach (ToolStripItem item in Items)
        {
            var text = TextRenderer.MeasureText(item.Text, Font, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.SingleLine).Width;
            item.Margin = new Padding(0, 0, item == Items[^1] ? 0 : gap, 0);
            item.Size = new Size(text + LogicalToDeviceUnits(9) * 2, LogicalToDeviceUnits(26));
            width += item.Width + gap;
        }

        return width;
    }

    protected override void OnMenuActivate(EventArgs e)
    {
        active = true;
        byKeyboard = MouseButtons == MouseButtons.None;
        Invalidate();
        base.OnMenuActivate(e);
    }

    protected override void OnMenuDeactivate(EventArgs e)
    {
        active = false;
        Invalidate();
        base.OnMenuDeactivate(e);
    }

    protected override bool ProcessCmdKey(ref Message m, Keys keyData)
    {
        // While the keyboard is in the menus, the window would otherwise take arrows and letters as its editing keys.
        // Space opens the window's own menu, which the base does.
        if (active && keyData != Keys.Space && (keyData & (Keys.Control | Keys.Alt)) == 0) return false;
        return base.ProcessCmdKey(ref m, keyData);
    }

    protected override bool ProcessDialogKey(Keys keyData)
    {
        byKeyboard = true;
        Invalidate();
        return base.ProcessDialogKey(keyData);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        // Windows also sends a move when a menu closes under a pointer that is still.
        if (pointer != MousePosition)
        {
            pointer = MousePosition;
            if (byKeyboard) Invalidate();
            byKeyboard = false;
        }

        base.OnMouseMove(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        // A menu repaints only itself when it is reached or left, but its ring is outside it.
        if (ringed != Ringed)
        {
            ringed = Ringed;
            Invalidate();
        }

        if (ringed is null) return;
        var g = e.Graphics;
        var state = g.Save();
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.Half;
        PaintUtil.Ring(g, ringed.Bounds, LogicalToDeviceUnits(8), LogicalToDeviceUnits(2));
        g.Restore(state);
    }

    protected override void WndProc(ref Message m)
    {
        // The ring's room above the menus belongs to the first row, which drags the window.
        if (m.Msg == WindowChrome.WM_NCHITTEST && PointToClient(WindowChrome.PointFrom(m.LParam)).Y < Padding.Top)
        {
            m.Result = WindowChrome.HTTRANSPARENT;
            return;
        }

        base.WndProc(ref m);
    }
}

/// <summary>Opaque dark drop-down menus.</summary>
static class Menus
{
    public static IReadOnlyList<string> SelfCheck()
    {
        var errors = new List<string>();
        var (dark, accent) = (Theme.IsDark, Theme.CurrentTint.Name);
        try
        {
            foreach (var theme in new[] { true, false })
            {
                Theme.Apply(theme, accent);
                var colors = new MenuColors();
                foreach (var fill in new[] { colors.MenuItemSelected, colors.MenuItemSelectedGradientBegin,
                    colors.MenuItemSelectedGradientEnd, colors.MenuItemPressedGradientBegin, colors.MenuItemPressedGradientEnd })
                    if (Theme.Contrast(Theme.Text, fill) < 4.5)
                        errors.Add($"{(theme ? "dark" : "light")} menu highlight needs readable foreground contrast");
            }
        }
        finally { Theme.Apply(dark, accent); }
        return errors;
    }
    public static ContextMenuStrip Create() => new()
    {
        Renderer = new ToolStripProfessionalRenderer(new MenuColors()) { RoundedEdges = false },
        ShowImageMargin = false,
        ShowCheckMargin = true,
        Font = Theme.Ui(9.5f),
        BackColor = Theme.Menu,
        ForeColor = Theme.Text,
    };

    public static ToolStripMenuItem Item(string text, bool isChecked, Action onClick, string? shortcut = null, bool enabled = true)
    {
        var item = new ToolStripMenuItem(text)
        {
            Checked = isChecked,
            ForeColor = enabled ? Theme.Text : Theme.Faint,
            ShortcutKeyDisplayString = shortcut,
            Enabled = enabled,
            Padding = new Padding(0, 3, 0, 3),
        };
        item.Click += (_, _) => onClick();
        return item;
    }

    public static ToolStripSeparator Separator() => new() { ForeColor = Theme.MenuBorder };

    public static ToolStripMenuItem Top(string text)
    {
        var item = new BarMenuItem(text) { AutoSize = false, Padding = Padding.Empty };
        var menu = (ToolStripDropDownMenu)item.DropDown;
        menu.ShowImageMargin = false;
        menu.ShowCheckMargin = true;
        menu.Font = Theme.Ui(9.5f);
        // Without an item the menu never opens, so there is never a chance to fill it.
        item.DropDownItems.Add(Separator());
        return item;
    }

    /// <summary>Replaces the items of <paramref name="menu"/>, built fresh each time it opens so they show the current state.</summary>
    public static void Fill(ToolStripMenuItem menu, IEnumerable<ToolStripItem> items)
    {
        var old = menu.DropDownItems.Cast<ToolStripItem>().ToList();
        menu.DropDownItems.Clear();
        foreach (var item in old) item.Dispose();
        menu.DropDownItems.AddRange(items.ToArray());
    }

    /// <summary>A menu's name in the menu bar. Its list opens a little below it and to its left.</summary>
    sealed class BarMenuItem(string text) : ToolStripMenuItem(text)
    {
        protected override Point DropDownLocation
        {
            get
            {
                var place = base.DropDownLocation;
                if (Owner is not { IsHandleCreated: true } bar) return place;
                var gap = bar.LogicalToDeviceUnits(4);
                var bottom = bar.PointToScreen(new Point(Bounds.Left, Bounds.Bottom));
                var work = Screen.FromPoint(bottom).WorkingArea;
                // Without room below it opens upward, and at the screen's edge it may not fit any further over; then it stays.
                if (place.Y >= bottom.Y - gap && bottom.Y + gap + DropDown.Height <= work.Bottom) place.Y = bottom.Y + gap;
                if (place.X - gap >= work.Left) place.X -= gap;
                return place;
            }
        }
    }

    public sealed class BarRenderer() : ToolStripProfessionalRenderer(new MenuColors())
    {
        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
        {
            if (e.ToolStrip is not MenuStrip) base.OnRenderToolStripBackground(e);
        }

        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            if (e.ToolStrip is not MenuStrip) base.OnRenderToolStripBorder(e);
        }

        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            if (e.Item.IsOnDropDown)
            {
                base.OnRenderMenuItemBackground(e);
                return;
            }

            if (!e.Item.Selected && !e.Item.Pressed) return;
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var bounds = new Rectangle(Point.Empty, e.Item.Size);
            g.PixelOffsetMode = PixelOffsetMode.Half;
            PaintUtil.Fill(g, bounds, e.Item.Owner!.LogicalToDeviceUnits(7), Theme.MenuBarHover);
        }

        // Colors are read when drawn, so the menus follow a switch of theme.
        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = !e.Item.Enabled ? Theme.Faint : e.Item.IsOnDropDown || e.Item.Selected || e.Item.Pressed ? Theme.Text : Theme.Body;
            if (!e.Item.IsOnDropDown)
            {
                e.TextRectangle = new Rectangle(Point.Empty, e.Item.Size);
                // Keeps the flag that hides the underlined letter until Alt is pressed.
                e.TextFormat = e.TextFormat & TextFormatFlags.HidePrefix | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine
                    | TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter;
            }

            base.OnRenderItemText(e);
        }

        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
        {
            e.ArrowColor = Theme.Muted;
            base.OnRenderArrow(e);
        }
    }

    /// <summary>Opens a dropdown's list under <paramref name="anchor"/>, at least as wide, and frees it once it closes.</summary>
    public static void ShowBelow(ContextMenuStrip menu, Control anchor, bool alignRight = false)
    {
        menu.MinimumSize = new Size(anchor.Width, 0);
        foreach (var item in menu.Items.OfType<ToolStripMenuItem>())
        {
            item.Padding = new Padding(0, anchor.LogicalToDeviceUnits(5), 0, anchor.LogicalToDeviceUnits(5));
            if (item.Checked) item.Font = Theme.Ui(menu.Font.SizeInPoints, FontStyle.Bold);
        }

        menu.HandleCreated += (_, _) => WindowChrome.Round(menu.Handle, Theme.MenuBorder);
        menu.Closed += (_, _) => { if (anchor.IsHandleCreated) anchor.BeginInvoke(menu.Dispose); };
        if (alignRight)
            menu.Show(anchor, new Point(anchor.Width, anchor.Height + 2), ToolStripDropDownDirection.BelowLeft);
        else
            menu.Show(anchor, new Point(0, anchor.Height + 2));
    }

    sealed class MenuColors : ProfessionalColorTable
    {
        public MenuColors() => UseSystemColors = false;
        public override Color ToolStripDropDownBackground => Theme.Menu;
        public override Color MenuBorder => Theme.MenuBorder;
        // The hovered item steps away from the menu's color: lighter on the dark theme, darker on the light one.
        static Color Highlight => Theme.IsDark ? Theme.Lift(Theme.Menu, 22) : Theme.Darken(Theme.Menu, 16);

        public override Color MenuItemBorder => Highlight;
        public override Color MenuItemSelected => Highlight;
        public override Color MenuItemSelectedGradientBegin => Highlight;
        public override Color MenuItemSelectedGradientEnd => Highlight;
        public override Color MenuItemPressedGradientBegin => Highlight;
        public override Color MenuItemPressedGradientMiddle => Highlight;
        public override Color MenuItemPressedGradientEnd => Highlight;
        public override Color CheckBackground => Theme.Menu;
        public override Color CheckSelectedBackground => Highlight;
        public override Color CheckPressedBackground => Highlight;
        public override Color ImageMarginGradientBegin => Theme.Menu;
        public override Color ImageMarginGradientMiddle => Theme.Menu;
        public override Color ImageMarginGradientEnd => Theme.Menu;
        public override Color SeparatorDark => Theme.MenuBorder;
        public override Color SeparatorLight => Theme.Menu;
    }
}
