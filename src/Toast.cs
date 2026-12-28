namespace VideoTrimmer;

/// <summary>
/// News that needs no answer, drawn as in WB Tunes: a small card over the picture that goes away by itself. Notices stay
/// long enough to read and wait while the pointer is on them; warnings, and notices marked sticky, stay until dismissed.
/// </summary>
sealed class Toast : GlassControl, ISurface
{
    readonly GlassLabel icon;
    readonly GlassLabel message;
    readonly GlassButton dismiss;
    readonly System.Windows.Forms.Timer? timer;

    public event Action<Toast>? Dismissed;

    public Toast(string text, bool warning, bool sticky)
    {
        Warning = warning;
        AccessibleRole = AccessibleRole.Alert;
        AccessibleName = text;
        icon = new GlassLabel { Text = warning ? "\uE7BA" : "\uE946", Font = Theme.Glyph(11.25f), ForeColor = warning ? Theme.Caution : Theme.Muted, AccessibleRole = AccessibleRole.Graphic };
        message = new GlassLabel { Text = text, Wrap = true };
        dismiss = new GlassButton { Icon = Icon.Close, Kind = ButtonKind.Quiet, ForeColor = Theme.Muted, AccessibleName = "Dismiss notification", SmallIcon = true };
        dismiss.Click += (_, _) => Dismissed?.Invoke(this);
        Controls.AddRange([icon, message, dismiss]);
        if (warning || sticky) return;
        timer = new System.Windows.Forms.Timer { Interval = Duration(text) };
        timer.Tick += (_, _) =>
        {
            // Someone reading it with the pointer on it gets a few more seconds once they move away.
            if (PointerIsOver)
            {
                timer.Interval = 4000;
                return;
            }

            timer.Stop();
            Dismissed?.Invoke(this);
        };
        timer.Start();
    }

    public Color Surface => Theme.Toast;
    public bool Warning { get; }
    public bool StaysUntilDismissed => timer is null;
    bool PointerIsOver => IsHandleCreated && Visible && ClientRectangle.Contains(PointToClient(Cursor.Position));

    /// <summary>Six seconds and one more for every 15 characters, between 8 and 30 seconds; in milliseconds.</summary>
    public static int Duration(string text) => (int)(Math.Clamp(6 + text.Length / 15.0, 8, 30) * 1000);

    /// <summary>Lays the toast out <paramref name="width"/> wide and returns the height that fits its message.</summary>
    public int Arrange(int width)
    {
        var top = S(11);
        var button = S(26);
        icon.SetBounds(S(14), top, S(18), button);
        dismiss.SetBounds(width - S(8) - button, top, button, button);
        var left = icon.Right + S(7);
        var textWidth = dismiss.Left - S(6) - left;
        var textHeight = Math.Min(message.MeasureHeight(textWidth), S(200));
        // One line sits level with the icon and the close button.
        message.SetBounds(left, top + Math.Max(0, (button - textHeight) / 2), textWidth, textHeight);
        return top * 2 + Math.Max(button, textHeight);
    }

    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        // It floats over the picture and the panels, so its corners are cut out rather than painted.
        using var path = PaintUtil.Rounded(new RectangleF(0, 0, Width, Height), S(10));
        var old = Region;
        Region = new Region(path);
        old?.Dispose();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        PaintBase(g);
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        PaintUtil.Stroke(g, new RectangleF(0.5f, 0.5f, Width - 1, Height - 1), S(10), Theme.ToastBorder);
        FocusRing.Paint(g, this);
    }

    /// <summary>Has a screen reader read the message out.</summary>
    public void Announce()
    {
        if (IsHandleCreated)
            AccessibilityObject.RaiseAutomationNotification(System.Windows.Forms.Automation.AutomationNotificationKind.Other,
                System.Windows.Forms.Automation.AutomationNotificationProcessing.ImportantAll, AccessibleName ?? "");
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) timer?.Dispose();
        base.Dispose(disposing);
    }

    public static IReadOnlyList<string> SelfCheck()
    {
        var errors = new List<string>();
        if (Duration("Saved.") != 8000 || Duration(new string('a', 150)) != 16000 || Duration(new string('a', 900)) != 30000)
            errors.Add("a toast stays 6 seconds plus one per 15 characters, between 8 and 30");
        using var notice = new Toast("Saved.", warning: false, sticky: false);
        using var sticky = new Toast("Saved.", warning: false, sticky: true);
        using var warning = new Toast("Failed.", warning: true, sticky: false);
        if (notice.StaysUntilDismissed || !sticky.StaysUntilDismissed || !warning.StaysUntilDismissed)
            errors.Add("only warnings and sticky notices stay until dismissed");
        var gone = 0;
        warning.Dismissed += _ => gone++;
        warning.dismiss.PerformClick();
        if (gone != 1) errors.Add("a toast's close button dismisses it");
        return errors;
    }
}

/// <summary>Tooltips in the app's colors: 12 px text on a rounded card, wrapped at 420 pixels.</summary>
sealed class GlassToolTip : ToolTip
{
    const TextFormatFlags Flags = TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl;
    static readonly Font TipFont = Theme.Ui(9);

    public GlassToolTip()
    {
        ShowAlways = true;
        OwnerDraw = true;
        Popup += (_, e) =>
        {
            if (e.AssociatedControl is not { } control) return;
            int S(int logical) => control.LogicalToDeviceUnits(logical);
            var text = TextRenderer.MeasureText(GetToolTip(control), TipFont, new Size(S(420 - 22), int.MaxValue), Flags);
            e.ToolTipSize = new Size(text.Width + S(22), text.Height + S(14));
        };
        Draw += (_, e) =>
        {
            var hdc = e.Graphics.GetHdc();
            var window = WindowChrome.WindowFromDC(hdc);
            e.Graphics.ReleaseHdc(hdc);
            var rounded = window != IntPtr.Zero && WindowChrome.Round(window, Theme.MenuBorder);
            e.Graphics.Clear(Theme.Menu);
            if (!rounded)
            {
                using var border = new Pen(Theme.MenuBorder);
                e.Graphics.DrawRectangle(border, 0, 0, e.Bounds.Width - 1, e.Bounds.Height - 1);
            }

            var x = e.AssociatedControl?.LogicalToDeviceUnits(11) ?? 11;
            var y = e.AssociatedControl?.LogicalToDeviceUnits(7) ?? 7;
            TextRenderer.DrawText(e.Graphics, e.ToolTipText, TipFont, new Rectangle(x, y, e.Bounds.Width - x * 2 + 2, e.Bounds.Height - y * 2 + 2), Theme.Text, Flags);
        };
    }
}
