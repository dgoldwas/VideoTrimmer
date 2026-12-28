namespace VideoTrimmer;

/// <summary>A dedicated status strip, outside the draggable window caption.</summary>
sealed class WorkStatus : GlassControl
{
    public GlassLabel Message { get; } = new() { AccessibleName = "Status" };
    readonly GlassProgress bar = new() { AccessibleName = "Operation progress" };
    readonly GlassLabel percent = new() { Font = Theme.Ui(9), Align = ContentAlignment.MiddleRight };
    bool busy;

    public bool Busy => busy;
    double progress = -1;

    public WorkStatus() => Controls.AddRange([Message, bar, percent]);

    public double Progress
    {
        get => progress;
        set
        {
            progress = value;
            bar.Value = value;
            percent.Text = value < 0 ? "" : $"{Math.Clamp(value, 0, 1):P0}";
            percent.AccessibleName = "Progress " + percent.Text;
        }
    }

    public void SetStatus(string text, StatusKind kind)
    {
        Message.Text = text;
        Message.AccessibleName = text;
        Message.ForeColor = kind == StatusKind.Error ? Theme.Caution : Theme.Text;
        busy = kind == StatusKind.Busy;
        bar.Visible = percent.Visible = busy;
        if (!busy) Progress = -1;
        PerformLayout();
        Invalidate();
        if (IsHandleCreated) AccessibilityNotifyClients(AccessibleEvents.NameChange, -1);
    }

    protected override void OnLayout(LayoutEventArgs levent)
    {
        base.OnLayout(levent);
        var pad = S(14);
        percent.SetBounds(Width - pad - S(48), 1, S(48), Height - 1);
        bar.SetBounds(percent.Left - S(10) - S(200), (Height - S(4)) / 2, S(200), S(4));
        Message.SetBounds(pad, 1, Math.Max(0, (busy ? bar.Left - S(18) : Width - pad) - pad), Height - 1);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        PaintBase(e.Graphics);
        using var line = new Pen(Theme.Hairline);
        e.Graphics.DrawLine(line, 0, 0, Width, 0);
    }
}

/// <summary>A thin progress line in the accent. Below zero the amount isn't known, and the whole line shows faintly.</summary>
sealed class GlassProgress : GlassControl
{
    double value = -1;

    public GlassProgress() => TabStop = false;

    public double Value
    {
        get => value;
        set
        {
            if (this.value == value) return;
            this.value = value;
            Invalidate();
            if (IsHandleCreated) AccessibilityNotifyClients(AccessibleEvents.ValueChange, -1);
        }
    }

    protected override AccessibleObject CreateAccessibilityInstance() => new ProgressAccessibleObject(this);

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        PaintBase(g);
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        var radius = Height / 2f;
        PaintUtil.Fill(g, ClientRectangle, radius, value < 0 ? Theme.Alpha(Theme.Accent, 89) : Theme.Outline);
        if (value > 0) PaintUtil.Fill(g, new RectangleF(0, 0, Math.Max(Height, (float)(Width * Math.Min(value, 1))), Height), radius, Theme.Accent);
    }

    sealed class ProgressAccessibleObject(GlassProgress owner) : ControlAccessibleObject(owner)
    {
        public override AccessibleRole Role => AccessibleRole.ProgressBar;
        public override string Value => owner.value < 0 ? "" : $"{Math.Clamp(owner.value, 0, 1):P0}";
    }
}
