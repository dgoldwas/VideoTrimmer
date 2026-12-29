using System.Runtime.InteropServices;

namespace VideoTrimmer;

/// <summary>
/// The window has no separate title bar: <see cref="TopBar"/> is the caption. The native frame stays for resizing,
/// snapping and the shadow; the client area is extended over where the caption was, and hit tests over the top bar are
/// answered as the caption, the top resize edge or the maximize button.
/// </summary>
public sealed partial class MainForm
{
    bool maximizePressed;

    void WireCaptionButtons()
    {
        topBar.Minimize.Click += (_, _) => WindowState = FormWindowState.Minimized;
        // Mouse clicks on maximize arrive as frame messages (see WndProc); this is for keyboard and screen readers.
        topBar.Maximize.Click += (_, _) => WindowChrome.ToggleMaximized(this);
        topBar.Close.Click += (_, _) => Close();
        topBar.Preferences.Click += (_, _) => ShowPreferences();
        tips.SetToolTip(topBar.Preferences, "Preferences (Ctrl+,)");
        tips.SetToolTip(topBar.Minimize, "Minimize");
        tips.SetToolTip(topBar.Close, "Close");
    }

    protected override void WndProc(ref Message m)
    {
        switch (m.Msg)
        {
            case WindowChrome.WM_NCCALCSIZE when m.WParam != IntPtr.Zero:
            {
                // Windows takes its borders on every side; then the caption is handed back to the client area. Maximized,
                // the window hangs past the screen's edge by its frame, so the top keeps that much back.
                var top = Marshal.PtrToStructure<WindowChrome.Rect>(m.LParam).Top;
                base.WndProc(ref m);
                var client = Marshal.PtrToStructure<WindowChrome.Rect>(m.LParam);
                client.Top = top + (WindowChrome.Maximized(this) ? WindowChrome.FrameThickness(this) : 0);
                Marshal.StructureToPtr(client, m.LParam, false);
                m.Result = IntPtr.Zero;
                return;
            }
            case WindowChrome.WM_NCHITTEST:
                base.WndProc(ref m);
                if (m.Result == WindowChrome.HTCLIENT) m.Result = CaptionHit(PointToClient(WindowChrome.PointFrom(m.LParam)));
                return;
            case WindowChrome.WM_NCMOUSEMOVE:
                var overMaximize = m.WParam == WindowChrome.HTMAXBUTTON;
                if (overMaximize) WindowChrome.TrackFrameLeave(this);
                else maximizePressed = false;
                topBar.Maximize.ShowPointer(overMaximize, overMaximize && maximizePressed);
                break;
            case WindowChrome.WM_NCMOUSELEAVE:
                maximizePressed = false;
                topBar.Maximize.ShowPointer(false, false);
                break;
            case WindowChrome.WM_NCLBUTTONDOWN or WindowChrome.WM_NCLBUTTONDBLCLK when m.WParam == WindowChrome.HTMAXBUTTON:
                // Handled here, or Windows would draw and track its own old-style button.
                maximizePressed = true;
                topBar.Maximize.ShowPointer(true, true);
                m.Result = IntPtr.Zero;
                return;
            case WindowChrome.WM_NCLBUTTONUP when m.WParam == WindowChrome.HTMAXBUTTON:
                var click = maximizePressed;
                maximizePressed = false;
                topBar.Maximize.ShowPointer(true, false);
                if (click) WindowChrome.ToggleMaximized(this);
                m.Result = IntPtr.Zero;
                return;
        }

        base.WndProc(ref m);
    }

    /// <summary>
    /// What a point in the client area is, for Windows. Only spots no control claims get here: the window's own
    /// background, and the top bar's empty parts and maximize button, which pass hit tests through to the window.
    /// </summary>
    IntPtr CaptionHit(Point point)
    {
        // The menus' row doesn't drag the window.
        if (!topBar.Bounds.Contains(point) || point.Y >= topBar.DragHeight) return WindowChrome.HTCLIENT;
        var edge = WindowChrome.FrameThickness(this);
        if (!WindowChrome.Maximized(this) && point.Y < edge)
            return point.X < edge ? WindowChrome.HTTOPLEFT : point.X >= ClientSize.Width - edge ? WindowChrome.HTTOPRIGHT : WindowChrome.HTTOP;
        var maximize = topBar.Maximize.Bounds;
        maximize.Offset(topBar.Location);
        return maximize.Contains(point) ? WindowChrome.HTMAXBUTTON : WindowChrome.HTCAPTION;
    }

    /// <summary>The top bar's two rows in a real window, at the usual size and the smallest: where things are, and what Windows is told they are.</summary>
    internal static IReadOnlyList<string> TopBarSelfCheck()
    {
        var errors = new List<string>();
        void Expect(bool condition, string message)
        {
            if (!condition) errors.Add("top bar: " + message);
        }

        using var form = new MainForm(null, checkForUpdates: false) { Opacity = 0, ShowInTaskbar = false };
        form.Show();
        Application.DoEvents();
        var bar = form.topBar;
        Expect(bar.FileName.Text == "" && bar.FileName.Width == 0, "nothing is named when nothing is open");
        IntPtr Hit(Rectangle place, int? y = null)
        {
            var point = bar.PointToScreen(new Point(place.Left + place.Width / 2, y ?? place.Top + place.Height / 2));
            // As Windows does, a window that lets the point through hands it to the one behind.
            var target = bar.GetChildAtPoint(bar.PointToClient(point)) ?? bar;
            var hit = SendMessage(target.Handle, WindowChrome.WM_NCHITTEST, IntPtr.Zero, WindowChrome.LParam(point));
            return hit == WindowChrome.HTTRANSPARENT ? SendMessage(form.Handle, WindowChrome.WM_NCHITTEST, IntPtr.Zero, WindowChrome.LParam(point)) : hit;
        }

        foreach (var smallest in new[] { false, true })
        {
            if (smallest) form.Size = form.MinimumSize;
            bar.FileName.Text = "— " + new string('W', 200);
            bar.Meta.Text = "01:23:45.678  ·  23.976 fps  ·  123,456 frames  ·  no audio  ·  12 subtitle tracks";
            bar.PerformLayout();
            var row = bar.DragHeight;
            Control[] order = [bar.Wordmark, bar.FileName, bar.Meta, bar.Open, bar.Preferences, bar.Minimize, bar.Maximize, bar.Close];
            for (var i = 1; i < order.Length; i++) Expect(order[i].Left >= order[i - 1].Right, $"{order[i].AccessibleName ?? order[i].Text} runs into what is left of it");
            Expect(order.All(control => control.Top >= 0 && control.Bottom <= row && control.Width > 0), "the first row holds all its parts");
            Expect(bar.Close.Right == form.ClientSize.Width && bar.Close.Top == 0, "the window buttons touch the window's corner");
            var menus = bar.Menu.Items.Cast<ToolStripItem>().Select(item => bar.RectangleToClient(bar.Menu.RectangleToScreen(item.Bounds))).ToArray();
            Expect(menus.All(menu => menu.Top == row && menu.Bottom < bar.Height && menu.Height == form.S(26)), "the menus are at the top of the second row");
            Expect(menus.Zip(menus.Skip(1)).All(pair => pair.Second.Left - pair.First.Right == form.S(2)), "the menus are the focus ring's width apart");
            Expect(bar.Menu.ClientRectangle.Contains(Rectangle.Inflate(bar.Menu.Items[0].Bounds, form.S(2), form.S(2)))
                && bar.Menu.ClientRectangle.Contains(Rectangle.Inflate(bar.Menu.Items[^1].Bounds, form.S(2), form.S(2))), "the focus ring fits around the menus");

            Expect(Hit(bar.Wordmark.Bounds) == WindowChrome.HTCAPTION, "the name drags the window");
            Expect(Hit(new Rectangle(0, 0, form.S(14), row)) == WindowChrome.HTCAPTION, "the first row's empty part drags the window");
            Expect(Hit(bar.Maximize.Bounds) == WindowChrome.HTMAXBUTTON, "Windows knows the maximize button, for snap layouts");
            Expect(new Control[] { bar.Open, bar.Preferences, bar.Minimize, bar.Close }.All(button => Hit(button.Bounds) == WindowChrome.HTCLIENT), "the first row's buttons take clicks");
            Expect(new Control[] { bar.Wordmark, bar.FileName, bar.Minimize, bar.Maximize, bar.Close }.All(control => Hit(control.Bounds, 1) == WindowChrome.HTTOP), "the top edge resizes the window all along");
            Expect(menus.All(menu => Hit(menu) == WindowChrome.HTCLIENT), "the menus take clicks");
            Expect(Hit(new Rectangle(bar.Width / 2, row, 2, bar.Height - row)) == WindowChrome.HTCLIENT, "the second row doesn't drag the window");
        }

        form.WindowState = FormWindowState.Maximized;
        Application.DoEvents();
        Expect(bar.Maximize.AccessibleName == "Restore down", "the maximize button restores a maximized window");
        Expect(Hit(bar.Close.Bounds, 0) == WindowChrome.HTCLIENT && Hit(bar.Maximize.Bounds, 0) == WindowChrome.HTMAXBUTTON, "maximized, the window buttons reach the screen's edge");
        Expect(form.tips.GetToolTip(bar.Preferences) == "Preferences (Ctrl+,)" && bar.Preferences.AccessibilityObject.Name == "Preferences", "the gear says what it is");
        Expect(form.EditItems().Any(item => item.Text == "Preferences…"), "Preferences is in the Edit menu too");
        form.Close();
        return errors;
    }
}
