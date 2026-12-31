namespace VideoTrimmer;

/// <summary>
/// <c>--render &lt;folder&gt;</c>: makes a short test clip, opens it, and saves pictures of the window and its menus in its main states,
/// so the UI can be looked at the same way every time without sending keys or clicks to the desktop. The pictures are
/// taken at the display scale of the monitor the window opens on, in the dark theme and then the light one.
/// </summary>
public sealed partial class MainForm
{
    static readonly TimeSpan RenderWait = TimeSpan.FromSeconds(30);

    public static int Render(string folder, string? project = null)
    {
        Directory.CreateDirectory(folder);
        var code = 1;
        using var form = new MainForm(null, checkForUpdates: false) { ShowInTaskbar = false };
        form.Shown += async (_, _) =>
        {
            try
            {
                if (project is null) await form.RenderStatesAsync(folder);
                else await form.RenderProjectAsync(project, folder);
                code = 0;
            }
            catch (Exception ex)
            {
                File.WriteAllText(Path.Combine(folder, "render-error.txt"), ex.ToString());
            }
            finally
            {
                form.skipSavePrompt = true;
                form.Close();
            }
        };
        Application.Run(form);
        return code;
    }

    async Task RenderStatesAsync(string folder)
    {
        if (runner.Ffmpeg is null) throw new InvalidOperationException("FFmpeg is needed to make the test clip.");
        var clip = Path.Combine(folder, "render-clip.mp4");
        await runner.RunAsync(runner.Ffmpeg,
        [
            "-y", "-hide_banner", "-loglevel", "error",
            "-f", "lavfi", "-i", "testsrc2=size=1280x720:rate=30:duration=20",
            "-f", "lavfi", "-i", "sine=frequency=440:duration=20",
            // Softer than the pattern's own colors, closer to real footage.
            "-vf", "hue=s=0.35",
            "-c:v", "libx264", "-pix_fmt", "yuv420p", "-g", "30",
            "-c:a", "aac",
            clip,
        ]);

        await Task.Delay(300);
        Save(this, folder, "1-empty");
        await RenderLooksAsync(folder, "empty");
        Save(Popup(topBar.FileMenu), folder, "1-file-menu", close: true);
        var highlighted = Popup(topBar.FileMenu);
        highlighted.Items.OfType<ToolStripMenuItem>().First(item => item.Enabled).Select();
        Save(highlighted, folder, "1-file-menu-highlighted", close: true);

        LoadVideo(clip);
        await Until(() => timeline.HasMedia && preview.Image is not null && filmstrip.Current is not null && filmstrip.Building is null);
        await Task.Delay(400);
        Save(this, folder, "2-loaded");
        // The window picture shows the classic frame over the top bar, so the bar is saved on its own too.
        Save(topBar, folder, "2-title-bar");

        // A trimmed segment shows its own thumbnails pinned to the handles.
        timeline.SetInFrame(120, followPlayhead: true);
        timeline.SetOutFrame(330, followPlayhead: false);
        await Until(() => anchorStrip is not null);
        await Task.Delay(400);
        Save(this, folder, "3-trimmed");
        await RenderLooksAsync(folder, "video", preferences: true);
        Save(Popup(topBar.EditMenu), folder, "3-edit-menu", close: true);

        ChooseExact(true);
        exportBar.SetOutputSize(ExportSize.Hd1080);
        await Task.Delay(200);
        Save(this, folder, "4-exact");

        timeline.ZoomBy(4);
        await Until(() => filmstrip.Current == DesiredStrip() && filmstrip.Building is null);
        await Until(() => anchorStrip is not null && anchorKey == timeline.AnchorRequest);
        await Task.Delay(400);
        Save(this, folder, "5-zoomed");

        // What an export looks like partway, without writing a file.
        timeline.Locked = true;
        exportBar.SetBusy(true);

        exportBar.Export.Text = "Exporting…";
        SetStatus("Tone-mapping HDR to SDR · Stereo AAC…", StatusKind.Busy);
        workStatus.Progress = 0.42;
        LayoutChrome();
        await Task.Delay(200);
        Save(this, folder, "6-exporting");
        var originalSize = Size;
        Size = MinimumSize;
        await Task.Delay(200);
        Save(this, folder, "6-exporting-small");
        Size = originalSize;
        exportBar.SetBusy(false);
        SetStatus("Ready.", StatusKind.Info);
        timeline.Locked = false;
        UpdateReadouts();
        LayoutChrome();

        await RenderHelpAsync(folder, "7");
        await SaveDialogAsync(new ShortcutsDialog(), folder, "7-shortcuts");
        await SaveDialogAsync(SeparateFilesCard(3), folder, "7-dialog-separate-files");
        await SaveDialogAsync(MessageBox.Create("holiday_trimmed.mp4 already exists.\n\nReplace it?", "VideoTrimmer", MessageBoxButtons.OKCancel, MessageBoxIcon.Warning, "Replace"), folder, "7-dialog-replace");
        await SaveDialogAsync(MessageBox.Create("Save the segments of holiday.mp4 as a project?", "VideoTrimmer", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question, "Save", "Don't save"), folder, "7-dialog-save");

        await SaveDialogAsync(new UpdateDialog(UpdateNotice.Available(NewRelease, CheckedVersion), _ => { }), folder, "7-update-available");
        await SaveDialogAsync(new UpdateDialog(UpdateNotice.UpToDate(CheckedVersion, NotesLink), _ => { }), folder, "7-update-none");
        await SaveDialogAsync(new UpdateDialog(UpdateNotice.Downloading(NewRelease, 0.42), _ => { }), folder, "7-update-downloading");

        // Sample news; nothing was exported.
        ShowToast(@"Saved: C:\Videos\holiday_trimmed.mp4", fromExport: true);
        await Task.Delay(200);
        Save(this, folder, "7-toast");
        ShowToast("Export failed: The video codec isn't supported in this container.\n\n" + ExportModeCopy.ConvertFailedHint("MP4", exact: false), warning: true);
        await Task.Delay(200);
        Save(this, folder, "7-toast-stack");
        Size = MinimumSize;
        await Task.Delay(300);
        Save(this, folder, "7-toast-stack-small");
        Size = originalSize;

        // The keyboard's focus ring, which otherwise shows only once Tab is pressed.
        ShowFocusRings(this);
        exportBar.Export.Focus();
        await Task.Delay(200);
        Save(this, folder, "7-focus-button");
        timeline.Focus();
        await Task.Delay(200);
        Save(this, folder, "7-focus-timeline");

        // Preferences, then the light theme with another tint. Nothing here is saved.
        await SaveDialogAsync(new PreferencesDialog(new AppSettings()), folder, "8-preferences");
        await SaveDialogAsync(new PreferencesDialog(new AppSettings()), folder, "8-preferences-smallest", smallest: true);
        await SaveDialogAsync(new PreferencesDialog(new AppSettings()), folder, "8-preferences-focus", focusRings: true);
        Theme.Apply(dark: false, "Sky");
        await Task.Delay(300);
        Save(this, folder, "9-light");
        await SaveDialogAsync(new PreferencesDialog(new AppSettings { DarkTheme = false, Accent = "Sky" }), folder, "9-light-preferences");
        await SaveDialogAsync(MessageBox.Create("holiday_trimmed.mp4 already exists.\n\nReplace it?", "VideoTrimmer", MessageBoxButtons.OKCancel, MessageBoxIcon.Warning, "Replace"), folder, "9-light-dialog");
        await SaveDialogAsync(new UpdateDialog(UpdateNotice.Available(NewRelease, CheckedVersion), _ => { }), folder, "9-light-update");
        Save(Popup(topBar.FileMenu), folder, "9-light-menu", close: true);
        await RenderHelpAsync(folder, "9-light");
    }

    /// <summary>The window as it is, and Preferences, in the looks to compare with WB Tunes. The dark first tint is back afterwards.</summary>
    async Task RenderLooksAsync(string folder, string state, bool preferences = false)
    {
        foreach (var (dark, tint) in new[] { (true, "Butter"), (true, "Sky"), (false, "Butter"), (false, "Sky") })
        {
            Theme.Apply(dark, tint);
            var look = $"look-{(dark ? "dark" : "light")}-{tint.ToLowerInvariant()}-";
            await Task.Delay(200);
            Save(this, folder, look + state);
            if (preferences) await SaveDialogAsync(new PreferencesDialog(new AppSettings { DarkTheme = dark, Accent = tint }), folder, look + "preferences");
        }

        Theme.Apply(dark: true, "Butter");
        await Task.Delay(200);
    }

    /// <summary>The Help menu, the Help window on a topic, the questions and a search, and About.</summary>
    async Task RenderHelpAsync(string folder, string prefix)
    {
        var menu = Popup(topBar.HelpMenu);
        await Task.Delay(100);
        using (var window = Picture(this))
        using (var list = Picture(menu))
        {
            // Where the menu is over the window; the picture leaves out the window's invisible borders.
            using (var g = Graphics.FromImage(window)) g.DrawImageUnscaled(list, menu.Left - Left - (Width - window.Width) / 2, menu.Top - Top);
            window.Save(Path.Combine(folder, prefix + "-help-menu.png"), System.Drawing.Imaging.ImageFormat.Png);
        }

        menu.Close();
        ShowHelp();
        await Task.Delay(300);
        Save(help!, folder, prefix + "-help");
        ShowHelp(HelpContent.ShortcutsAnchor);
        await Task.Delay(200);
        Save(help!, folder, prefix + "-help-shortcuts");
        help!.SearchFor("exact frames");
        await Task.Delay(200);
        Save(help, folder, prefix + "-help-search");
        help.SearchFor("zebra");
        help.Size = help.MinimumSize;
        await Task.Delay(200);
        Save(help, folder, prefix + "-help-none-small");
        help.Close();
        await SaveDialogAsync(AboutCard(), folder, prefix + "-about");
    }

    async Task RenderProjectAsync(string project, string folder)
    {
        OpenProjectFile(project);
        if (drop.Enabled) throw new InvalidOperationException("The empty prompt must not accept clicks during loading.");
        await Until(() => projectPath == project && timeline.HasMedia);
        var saved = CutList.Load(File.ReadAllText(project));
        var expected = CutList.Rescale(saved.Segments, saved.Fps, timeline.Fps);
        if (!timeline.AllSegments.SequenceEqual(expected)) throw new InvalidOperationException("Project cuts changed when reopened.");
        timeline.SetPlayhead(timeline.AllSegments[0].In);
        await Until(() => preview.Image is not null);
        previewTimer.Stop();
        accurateTimer.Stop();
        await GrabPreviewAsync(timeline.PlayheadFrame, accurate: true);
        if (preview.Image is null) throw new InvalidOperationException("The project's preview did not load.");
        Save(this, folder, "project-opened");
        var originalSize = Size;
        Size = MinimumSize;
        LayoutChrome();
        Save(this, folder, "project-opened-small");
        if (!side.ContentFits) throw new InvalidOperationException("Project controls overlap at the minimum window size.");
        Size = originalSize;
        LayoutChrome();
        Save(preview, folder, "project-tonemapped-preview");
        using var mapped = new Bitmap(preview.Image);
        using var raw = await stills.CaptureAsync(input!, duration, timeline.SeekTime(timeline.PlayheadFrame), true, "scale=" + PreviewWidth() + ":-2", 2, CancellationToken.None);
        if (raw is null) throw new InvalidOperationException("Could not make the unprocessed comparison frame.");
        raw.Save(Path.Combine(folder, "project-unprocessed-preview.png"));
        double difference = 0;
        var samples = 0;
        for (var y = 0; y < Math.Min(raw.Height, mapped.Height); y += 8)
            for (var x = 0; x < Math.Min(raw.Width, mapped.Width); x += 8)
            {
                var a = raw.GetPixel(x, y);
                var b = mapped.GetPixel(x, y);
                difference += (Math.Abs(a.R - b.R) + Math.Abs(a.G - b.G) + Math.Abs(a.B - b.B)) / 3d;
                samples++;
            }
        difference /= Math.Max(1, samples);
        if (sourceColor.IsHdr && difference < 1) throw new InvalidOperationException("The HDR preview still looks like the unprocessed frame.");

        // Exercise the real playback producer silently; it shares neither the still command nor its cache.
        var shown = new TaskCompletionSource<long>();
        void Frame(long frame) => shown.TrySetResult(frame);
        player.FrameShown += Frame;
        var first = timeline.AllSegments[0];
        var size = new Size(640, Math.Max(2, (int)Math.Round(640 / aspect / 2) * 2));
        if (!player.Play(input!, [new Segment(first.In, Math.Min(first.Out, first.In + 48))], fps, first.In, size, false, sourceColor, previewUseLibplacebo))
            throw new InvalidOperationException("Project playback did not start.");
        await shown.Task.WaitAsync(RenderWait);
        Save(preview, folder, "project-playback-preview");
        player.FrameShown -= Frame;
        StopPlayback();
        File.WriteAllText(Path.Combine(folder, "project-check.json"), System.Text.Json.JsonSerializer.Serialize(new
        {
            input, sourceColor, previewUseLibplacebo, segments = timeline.AllSegments,
            meanPreviewDifference = difference, playbackFrame = shown.Task.Result,
        }, new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
    }

    /// <summary>Shows a dialog over the window without waiting on it, saves its picture and closes it.</summary>
    async Task SaveDialogAsync(Form dialog, string folder, string name, bool smallest = false, bool focusRings = false)
    {
        using (dialog)
        {
            dialog.StartPosition = FormStartPosition.Manual;
            dialog.Location = Location;
            // Closing Preferences without OK puts back the look its settings had, which is the one showing.
            dialog.Show(this);
            if (smallest) dialog.Size = dialog.MinimumSize;
            if (focusRings)
            {
                // The first paint asks Windows to hide the cues, so wait for that before showing them.
                await Task.Delay(300);
                ShowFocusRings(dialog);
                dialog.Activate();
            }

            await Task.Delay(300);
            Save(dialog, folder, name);
            dialog.Close();
        }
    }

    static void ShowFocusRings(Form form) => SendMessage(form.Handle, 0x0127, (IntPtr)(2 | (1 << 16)), IntPtr.Zero); // WM_CHANGEUISTATE: UIS_CLEAR, UISF_HIDEFOCUS

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern IntPtr SendMessage(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam);

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern bool PrintWindow(IntPtr hwnd, IntPtr hdc, uint flags);

    [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
    static extern int DwmGetWindowAttribute(IntPtr hwnd, int attribute, out WindowChrome.Rect value, int size);

    static ToolStripDropDown Popup(ToolStripMenuItem menu)
    {
        menu.ShowDropDown();
        return menu.DropDown;
    }

    static async Task Until(Func<bool> done)
    {
        var started = DateTime.UtcNow;
        while (!done())
        {
            if (DateTime.UtcNow - started > RenderWait) throw new TimeoutException("The window did not settle in time.");
            await Task.Delay(100);
        }
    }

    /// <summary>A window as Windows shows it, frame, rounded corners and all, even when others cover it; a control as it draws itself.</summary>
    static Bitmap Picture(Control control)
    {
        var bitmap = new Bitmap(control.Width, control.Height);
        if (control is Form)
        {
            using (var g = Graphics.FromImage(bitmap))
            {
                var hdc = g.GetHdc();
                var drawn = PrintWindow(control.Handle, hdc, 2); // PW_RENDERFULLCONTENT
                g.ReleaseHdc(hdc);
                if (drawn && DwmGetWindowAttribute(control.Handle, 9, out var frame, 16) == 0) // DWMWA_EXTENDED_FRAME_BOUNDS
                {
                    // The window's own size takes in the invisible borders it is resized by.
                    var visible = Rectangle.Intersect(new Rectangle(Point.Empty, bitmap.Size),
                        Rectangle.FromLTRB(frame.Left - control.Left, frame.Top - control.Top, frame.Right - control.Left, frame.Bottom - control.Top));
                    if (visible is { Width: > 0, Height: > 0 })
                    {
                        using (bitmap) return bitmap.Clone(visible, bitmap.PixelFormat);
                    }
                }
            }
        }

        control.DrawToBitmap(bitmap, new Rectangle(Point.Empty, control.Size));
        return bitmap;
    }

    static void Save(Control control, string folder, string name, bool close = false)
    {
        using var bitmap = Picture(control);
        bitmap.Save(Path.Combine(folder, name + ".png"), System.Drawing.Imaging.ImageFormat.Png);
        // The menu bar keeps its drop-downs, so they are only closed.
        if (close && control is ToolStripDropDown menu)
            menu.Close();
    }
}
