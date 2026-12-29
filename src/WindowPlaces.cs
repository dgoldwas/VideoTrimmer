using System.Runtime.InteropServices;
using System.Text.Json;

namespace VideoTrimmer;

/// <summary>A monitor: where it is on the desktop, the part of it windows can use, and its scale.</summary>
readonly record struct Display(string Name, Rectangle Bounds, Rectangle Work, int Dpi, bool Primary)
{
    public static List<Display> All() => Screen.AllScreens.Select(Of).ToList();

    public static Display Of(Screen screen) => new(screen.DeviceName, screen.Bounds, screen.WorkingArea, DpiOf(screen), screen.Primary);

    static int DpiOf(Screen screen)
    {
        var center = new Point(screen.Bounds.Left + screen.Bounds.Width / 2, screen.Bounds.Top + screen.Bounds.Height / 2);
        return GetDpiForMonitor(MonitorFromPoint(center, 2), 0, out var x, out _) == 0 && x > 0 ? (int)x : 96;
    }

    [DllImport("user32.dll")]
    static extern IntPtr MonitorFromPoint(Point point, uint flags);

    [DllImport("shcore.dll")]
    static extern int GetDpiForMonitor(IntPtr monitor, int type, out uint x, out uint y);
}

/// <summary>
/// Where a window was, in desktop pixels, and the monitor it was on. A maximized window keeps the size and position it
/// goes back to. Being minimized is never kept.
/// </summary>
sealed record WindowPlace
{
    public int X { get; init; }
    public int Y { get; init; }
    public int Width { get; init; }
    public int Height { get; init; }
    public bool Maximized { get; init; }
    public string Monitor { get; init; } = "";
    /// <summary>The monitor's edges, then its work area's: left, top, right, bottom.</summary>
    public int[] MonitorBounds { get; init; } = [];
    public int[] MonitorWork { get; init; } = [];
    public int Dpi { get; init; }

    const int Far = 1_000_000;

    static int[] Edges(Rectangle r) => [r.Left, r.Top, r.Right, r.Bottom];

    static Rectangle? FromEdges(int[]? e) =>
        e is { Length: 4 } && e.All(v => Math.Abs((long)v) <= Far) && e[2] > e[0] && e[3] > e[1] ? Rectangle.FromLTRB(e[0], e[1], e[2], e[3]) : null;

    static int Scale(int value, int to, int from) => (int)Math.Round((double)value * to / from);

    static long Overlap(Rectangle a, Rectangle b)
    {
        var shared = Rectangle.Intersect(a, b);
        return (long)shared.Width * shared.Height;
    }

    /// <param name="normal">The window's bounds when neither maximized nor minimized.</param>
    /// <param name="on">The monitor the window is on now.</param>
    public static WindowPlace Create(Rectangle normal, bool maximized, Display on, IReadOnlyList<Display> displays)
    {
        // A maximized window can be sent to another monitor, and it should come back there.
        if (maximized)
        {
            var from = displays.OrderByDescending(display => Overlap(display.Bounds, normal)).FirstOrDefault(on);
            if (from.Bounds != on.Bounds) normal = Carry(normal, from.Work, from.Dpi, on);
        }

        return new WindowPlace
        {
            X = normal.X, Y = normal.Y, Width = normal.Width, Height = normal.Height, Maximized = maximized,
            Monitor = on.Name, MonitorBounds = Edges(on.Bounds), MonitorWork = Edges(on.Work), Dpi = on.Dpi,
        };
    }

    /// <summary>False for values that no window could have had, as in a damaged file.</summary>
    public bool Valid => Width is >= 50 and <= Far && Height is >= 50 and <= Far && Math.Abs((long)X) <= Far && Math.Abs((long)Y) <= Far && Dpi is >= 48 and <= 960;

    /// <summary>
    /// The bounds to open with on the monitors there are now: just as saved when the window's monitor hasn't changed and
    /// its title bar can be reached, otherwise moved and shrunk into a work area. Null when the values are damaged.
    /// </summary>
    public Rectangle? Fit(IReadOnlyList<Display> displays)
    {
        if (!Valid || displays.Count == 0) return null;
        var saved = new Rectangle(X, Y, Width, Height);
        var bounds = FromEdges(MonitorBounds);
        var work = FromEdges(MonitorWork);

        // Windows can renumber monitors, so one in the same place counts before one with the same name.
        var home = displays.Where(d => d.Bounds == bounds).OrderByDescending(d => d.Name == Monitor).Select(d => (Display?)d).FirstOrDefault();
        if (home is { } same && same.Work == work && same.Dpi == Dpi && Reachable(saved, displays)) return saved;
        home ??= displays.Where(d => d.Name == Monitor).Select(d => (Display?)d).FirstOrDefault();
        home ??= displays.Where(d => Overlap(d.Work, saved) > 0).OrderByDescending(d => Overlap(d.Work, saved)).Select(d => (Display?)d).FirstOrDefault();
        var target = home ?? displays.OrderByDescending(d => d.Primary).First();
        return Carry(saved, work ?? target.Work, Dpi, target);
    }

    /// <summary>The same place on another monitor: as far from its corner and as large, at its scale, and inside its work area.</summary>
    static Rectangle Carry(Rectangle window, Rectangle from, int dpi, Display to) => Inside(new Rectangle(
        to.Work.X + Scale(window.X - from.X, to.Dpi, dpi), to.Work.Y + Scale(window.Y - from.Y, to.Dpi, dpi),
        Scale(window.Width, to.Dpi, dpi), Scale(window.Height, to.Dpi, dpi)), to.Work);

    public static Rectangle Inside(Rectangle window, Rectangle work)
    {
        var width = Math.Min(window.Width, work.Width);
        var height = Math.Min(window.Height, work.Height);
        return new Rectangle(Math.Clamp(window.X, work.Left, work.Right - width), Math.Clamp(window.Y, work.Top, work.Bottom - height), width, height);
    }

    /// <summary>True when enough of the title bar shows to drag the window by, and the window is no larger than the desktop.</summary>
    static bool Reachable(Rectangle window, IReadOnlyList<Display> displays)
    {
        var desktop = displays.Select(d => d.Bounds).Aggregate(Rectangle.Union);
        return displays.Any(d =>
        {
            // A window against a monitor's edge has an invisible border, and can be a little larger than the work area.
            var slack = Scale(16, d.Dpi, 96);
            var title = Rectangle.Intersect(new Rectangle(window.X, window.Y, window.Width, Scale(32, d.Dpi, 96)), d.Work);
            return window.Width <= desktop.Width + slack && window.Height <= desktop.Height + slack
                && title.Width >= Math.Min(window.Width, Scale(160, d.Dpi, 96)) && title.Height >= Scale(20, d.Dpi, 96);
        });
    }
}

/// <summary>
/// Remembers where each window was, in <c>windows.json</c> beside the settings but apart from them, so that canceling
/// Preferences doesn't undo it. The file is read again for each write: another copy of the app may have changed it.
/// </summary>
sealed class WindowPlaces(string path)
{
    static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    public static string DefaultPath => Path.Combine(Path.GetDirectoryName(AppSettings.DefaultPath)!, "windows.json");

    Dictionary<string, JsonElement> Read()
    {
        try
        {
            return JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(File.ReadAllText(path)) ?? new();
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException or JsonException)
        {
            return new();
        }
    }

    /// <summary>The window's saved place, or null when there is none or it is damaged. Damage to one window's place leaves the others.</summary>
    public WindowPlace? Find(string window) => Find(window, out _);

    /// <param name="unreadable">True when the file stayed busy or refused, so there may be a saved place that isn't known.</param>
    public WindowPlace? Find(string window, out bool unreadable)
    {
        unreadable = false;
        for (int attempt = 0; ; attempt++)
        {
            try
            {
                return Read().TryGetValue(window, out var saved) && saved.Deserialize<WindowPlace>() is { Valid: true } place ? place : null;
            }
            catch (Exception e) when (attempt < 9 && e is IOException or UnauthorizedAccessException)
            {
                System.Threading.Thread.Sleep(20);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
            {
                unreadable = ex is not JsonException;
                return null;
            }
        }
    }

    /// <summary>Returns false when the file can't be written; the next move or close tries again.</summary>
    public bool Save(string window, WindowPlace place)
    {
        lock (Gate) return SaveLocked(window, place);
    }

    static readonly object Gate = new();

    bool SaveLocked(string window, WindowPlace place)
    {
        var temporary = $"{path}.{Environment.ProcessId}.tmp";
        for (int attempt = 0; ; attempt++)
        {
            try
            {
                var all = Read();
                all[window] = JsonSerializer.SerializeToElement(place);
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                File.WriteAllText(temporary, JsonSerializer.Serialize(all, Options));
                File.Move(temporary, path, overwrite: true);
                return true;
            }
            catch (Exception e) when (attempt < 9 && e is IOException or UnauthorizedAccessException)
            {
                System.Threading.Thread.Sleep(20);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                try { File.Delete(temporary); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
                return false;
            }
        }
    }

    /// <summary>
    /// The placing rules on made-up monitors, then the app's real windows opened, moved and closed on this one, with a
    /// throwaway file.
    /// </summary>
    public static IReadOnlyList<string> SelfCheck()
    {
        var errors = new List<string>();
        void Expect(bool condition, string message)
        {
            if (!condition) errors.Add(message);
        }

        // The main monitor, one to its left at 150%, and one above it.
        var main = new Display("1", new(0, 0, 1920, 1080), new(0, 0, 1920, 1040), 96, true);
        var left = new Display("2", new(-2880, -200, 2880, 1620), new(-2880, -200, 2880, 1560), 144, false);
        var above = new Display("3", new(0, -1440, 2560, 1440), new(0, -1440, 2560, 1400), 96, false);
        Display[] all = [main, left, above];
        foreach (var (on, at) in new[] { (main, new Rectangle(100, 80, 1000, 700)), (left, new(-2700, -150, 1500, 1050)), (above, new(300, -1300, 1200, 800)) })
        {
            Expect(WindowPlace.Create(at, false, on, all).Fit(all) == at, $"a window on monitor {on.Name} comes back exactly");
            Expect(WindowPlace.Create(at, false, on, all).Fit([.. all.Select(d => d with { Name = d.Name + "x" })]) == at, $"renumbering monitors leaves a window on monitor {on.Name}");
        }

        var onLeft = WindowPlace.Create(new(-2700, -150, 1500, 1050), false, left, all);
        Expect(onLeft.Fit([main]) == new Rectangle(120, 33, 1000, 700), "a window whose monitor is gone moves to the main one, at its scale");
        Expect(WindowPlace.Create(new(300, -1300, 2400, 1300), false, above, all).Fit([main]) == new Rectangle(0, 0, 1920, 1040), "a window too big for the monitor left shrinks to its work area");
        var moved = left with { Bounds = new(1920, 0, 2880, 1620), Work = new(1920, 0, 2880, 1560) };
        Expect(onLeft.Fit([main, moved]) == new Rectangle(2100, 50, 1500, 1050), "a window follows its monitor to another side");
        Expect(onLeft.Fit([main, left with { Dpi = 96 }]) == new Rectangle(-2760, -167, 1000, 700), "a window follows its monitor's new scale");
        Expect(WindowPlace.Create(new(5000, 4000, 1000, 700), false, main, all).Fit(all) == new Rectangle(920, 340, 1000, 700), "a window off every screen comes back onto its own");
        Expect(WindowPlace.Create(new(100, -20000, 1000, 700), false, main, all).Fit(all) == new Rectangle(100, 0, 1000, 700), "a window's title bar can always be reached");
        Expect(WindowPlace.Create(new(100, 1035, 1000, 700), false, main, all).Fit(all) == new Rectangle(100, 340, 1000, 700), "a title bar behind the taskbar is brought back");
        Expect(WindowPlace.Create(new(-7, 0, 974, 1047), false, main, [main]).Fit([main]) == new Rectangle(-7, 0, 974, 1047), "a window snapped to the edge stays there");
        Expect(WindowPlace.Create(new(1850, 100, 1000, 700), false, main, all).Fit(all) is { Right: <= 1920 }, "a window with only a sliver showing is brought back");
        var carried = WindowPlace.Create(new(100, 80, 1000, 700), true, left, all);
        Expect(carried.Maximized && carried.Fit(all) == new Rectangle(-2730, -80, 1500, 1050), "a window maximized on another monitor than it was sized on goes back to that one");
        Expect((onLeft with { Width = 0 }).Fit(all) is null && (onLeft with { X = int.MinValue }).Fit(all) is null && (onLeft with { Dpi = 0 }).Fit(all) is null, "impossible values are ignored");
        Expect((onLeft with { MonitorBounds = null!, MonitorWork = [1], Monitor = null! }).Fit(all) is not null, "a place without its monitor is still used");

        var folder = Path.Combine(Path.GetTempPath(), "vt-windows-check-" + Guid.NewGuid().ToString("N"));
        var path = Path.Combine(folder, "windows.json");
        var places = new WindowPlaces(path);
        try
        {
            CheckWindow("Main", () => new MainForm(null, checkForUpdates: false, places: places), resizable: true);
            CheckWindow("Preferences", () => new PreferencesDialog(new AppSettings(), places), resizable: true);
            CheckWindow("Help", () => new HelpWindow(null, places, (_, _) => { }), resizable: true);
            CheckWindow("Shortcuts", () => new ShortcutsDialog(places), resizable: false);
            Expect(places.Find("Main") is not null && places.Find("Preferences") is not null, "each window has its own place");

            // One damaged place, then a damaged file.
            var text = File.ReadAllText(path);
            foreach (var damage in new[] { "\"oops\"", "null", """{"X":"left"}""", """{"X":5,"Y":5,"Width":-3,"Height":9999999,"Dpi":96}""" })
            {
                File.WriteAllText(path, $$"""{"Main":{{damage}},"Preferences":{{JsonSerializer.Serialize(places.Find("Preferences"))}}}""");
                Expect(places.Find("Main") is null && places.Find("Preferences") is not null, $"a damaged place ({damage}) is ignored and the others stay");
            }

            foreach (var damage in new[] { "{ not json", "", "[1]", "null" })
            {
                File.WriteAllText(path, damage);
                using var form = new MainForm(null, checkForUpdates: false, places: places) { Opacity = 0, ShowInTaskbar = false };
                form.Show();
                Application.DoEvents();
                var work = Screen.FromControl(form).WorkingArea;
                Expect(work.Contains(form.Bounds) && Math.Abs(form.Left + form.Width / 2 - work.Left - work.Width / 2) <= 1, $"a damaged file ({damage}) opens the window centered");
                form.Close();
                Expect(places.Find("Main") is not null, "a damaged file is replaced");
            }
        }
        finally
        {
            try { Directory.Delete(folder, recursive: true); } catch (IOException) { }
        }

        return errors;

        void CheckWindow(string name, Func<Form> create, bool resizable)
        {
            Form Open()
            {
                var form = create();
                form.Opacity = 0;
                form.ShowInTaskbar = false;
                form.Show();
                // Shown arrives as a message.
                Application.DoEvents();
                return form;
            }

            Rectangle place;
            using (var form = Open())
            {
                var work = Screen.FromControl(form).WorkingArea;
                place = new Rectangle(work.Left + 31, work.Top + 17, form.Width, form.Height);
                if (resizable) place.Size = new Size(Math.Max(form.MinimumSize.Width, form.Width - 40), Math.Max(form.MinimumSize.Height, form.Height - 30));
                form.Bounds = place;
                // Long enough for the save that follows a move; the window stays open, as if the app then crashed.
                var until = DateTime.UtcNow.AddSeconds(5);
                while (places.Find(name) is null && DateTime.UtcNow < until)
                {
                    Application.DoEvents();
                    Thread.Sleep(20);
                }

                Expect(places.Find(name) is { } early && new Rectangle(early.X, early.Y, early.Width, early.Height) == place, $"{name} saves its place soon after a move");
                form.Left += 9;
                place.X += 9;
                // For Preferences this is a cancel.
                form.Close();
            }

            using (var form = Open())
            {
                Expect(form.Bounds == place && form.WindowState == FormWindowState.Normal, $"{name} opens where it was closed: {place}, not {form.Bounds}");
                if (!resizable) return;
                form.WindowState = FormWindowState.Maximized;
                form.Close();
            }

            Expect(places.Find(name) is { Maximized: true } saved && new Rectangle(saved.X, saved.Y, saved.Width, saved.Height) == place, $"{name} keeps its normal place while maximized");
            using (var form = Open())
            {
                Expect(WindowChrome.Maximized(form), $"{name} opens maximized again");
                form.WindowState = FormWindowState.Normal;
                Expect(form.Bounds == place, $"{name} goes back to its normal place from maximized: {place}, not {form.Bounds}");
                form.WindowState = FormWindowState.Minimized;
                form.Close();
            }

            using (var form = Open())
            {
                Expect(form.WindowState == FormWindowState.Normal && form.Bounds == place, $"{name} never opens minimized");
                form.WindowState = FormWindowState.Maximized;
                form.WindowState = FormWindowState.Minimized;
                form.Close();
            }

            using (var form = Open())
            {
                Expect(WindowChrome.Maximized(form), $"{name} minimized from maximized opens maximized");
                form.WindowState = FormWindowState.Normal;
                form.Close();
            }

            // A window from a monitor that is gone is fitted here, and keeps its old place until it is moved.
            var gone = places.Find(name)! with { X = -9000, Y = -9000, Monitor = "gone", MonitorBounds = [-9100, -9100, -7000, -8000], MonitorWork = [-9100, -9100, -7000, -8000] };
            places.Save(name, gone);
            using (var form = Open())
            {
                Expect(Screen.FromControl(form).WorkingArea.Contains(form.Bounds), $"{name} comes back from a monitor that is gone");
                form.Close();
            }

            Expect(places.Find(name)?.X == -9000, $"{name} waits for its monitor until it is moved");

            // Another program holds the file for longer than the tries to read it, and lets go before the window closes.
            var before = File.ReadAllText(path);
            foreach (var move in new[] { false, true })
            {
                Form form;
                using (File.Open(path, FileMode.Open, FileAccess.Read, FileShare.None)) form = Open();
                using (form)
                {
                    if (move) form.Left += 9;
                    place = form.Bounds;
                    form.Close();
                }

                if (move) Expect(places.Find(name) is { } after && after.X == place.X && after.Y == place.Y, $"{name} saves its place when it is moved after its file was busy");
                else Expect(File.ReadAllText(path) == before, $"{name} leaves its saved place alone when the file was busy as it opened");
            }
        }
    }
}

/// <summary>
/// Opens one window where it was last, and saves its place shortly after it is moved or resized and again as it closes.
/// </summary>
sealed class WindowMemory
{
    readonly Form form;
    readonly string name;
    readonly WindowPlaces? places;
    readonly bool resizable;
    readonly System.Windows.Forms.Timer settle = new() { Interval = 500 };
    Rectangle normal;
    bool maximized;
    bool tracking;
    /// <summary>What the file holds, or stands for: a window that had to be fitted elsewhere keeps its old place until it is moved.</summary>
    (Rectangle Normal, bool Maximized, string Monitor)? known;
    /// <summary>The file couldn't be read, so the default place isn't saved over the one it may hold until the window is moved.</summary>
    bool unreadable;

    /// <param name="places">Null to remember nothing, as for <c>--render</c>.</param>
    /// <param name="resizable">False for a window with a fixed size, which keeps only its position.</param>
    public WindowMemory(Form form, string name, WindowPlaces? places, bool resizable = true)
    {
        (this.form, this.name, this.places, this.resizable) = (form, name, places, resizable);
        if (places is null) return;
        settle.Tick += (_, _) => Save();
        form.Shown += (_, _) =>
        {
            tracking = true;
            Track();
            if (known is not null || unreadable) known = Now();
        };
        form.Move += (_, _) => Changed();
        form.Resize += (_, _) => Changed();
        form.FormClosing += (_, _) =>
        {
            Track();
            Save();
        };
        form.Disposed += (_, _) => settle.Dispose();
    }

    /// <summary>
    /// Call once the window has its handle and its default size, before it shows. Returns false when there is no saved
    /// place, and the window should open where it does by default.
    /// </summary>
    public bool Restore()
    {
        if (places?.Find(name, out unreadable) is not { } saved) return false;
        if (!resizable) saved = saved with { Width = form.Width * saved.Dpi / form.DeviceDpi, Height = form.Height * saved.Dpi / form.DeviceDpi };
        if (saved.Fit(Display.All()) is not { } bounds) return false;
        form.StartPosition = FormStartPosition.Manual;
        // Reaching a monitor with another scale resizes the window, so the size is set once it is there.
        form.Location = bounds.Location;
        if (resizable)
        {
            form.Bounds = bounds;
            if (form.Bounds != bounds) form.Bounds = bounds;
            // Set while the handle is being made, the state would be lost again.
            if (saved.Maximized) form.Load += (_, _) => form.WindowState = FormWindowState.Maximized;
        }

        (normal, maximized) = (bounds, resizable && saved.Maximized);
        known = (normal, maximized, "");
        return true;
    }

    void Changed()
    {
        if (!tracking) return;
        Track();
        settle.Stop();
        settle.Start();
    }

    /// <summary>The form's own state can lag inside a size message, so Windows is asked.</summary>
    void Track()
    {
        if (!tracking || !form.IsHandleCreated || WindowChrome.Minimized(form)) return;
        maximized = WindowChrome.Maximized(form);
        if (!maximized) normal = form.Bounds;
    }

    (Rectangle, bool, string) Now() => (normal, maximized, Screen.FromHandle(form.Handle).DeviceName);

    void Save()
    {
        settle.Stop();
        // Minimized, it is on no monitor; what it was before is saved already or was just tracked.
        if (!tracking || !form.IsHandleCreated || normal.IsEmpty) return;
        var now = Now();
        if (now == known) return;
        var on = Display.Of(Screen.FromHandle(form.Handle));
        if (places!.Save(name, WindowPlace.Create(normal, maximized, on, Display.All()))) known = now;
    }
}
