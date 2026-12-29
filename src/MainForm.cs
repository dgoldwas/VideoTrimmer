using System.Globalization;

namespace VideoTrimmer;

public sealed partial class MainForm : Form
{
    static readonly string VideoFilter = "Video files|" + string.Join(";", OutputFormats.VideoExtensions.Select(e => "*" + e)) + "|All files|*.*";
    const string ReadyHint = "Ready";

    readonly FfmpegRunner runner = new();
    readonly StillCapture stills;
    readonly FilmstripService filmstrip;
    readonly EditPlayer player;
    readonly System.Windows.Forms.Timer previewTimer = new() { Interval = 60 };
    readonly System.Windows.Forms.Timer accurateTimer = new() { Interval = 220 };
    readonly System.Windows.Forms.Timer filmTimer = new() { Interval = 200 };
    readonly GlassToolTip tips = new();
    readonly string? startupPath;
    readonly AppSettings settings;
    readonly WindowPlaces? places;
    readonly WindowMemory memory;

    readonly TopBar topBar = new();
    readonly WorkStatus workStatus = new();
    readonly DropPrompt drop = new();
    readonly Panel previewHost = new();
    readonly PictureBox preview = new();
    readonly TransportBar transport = new();
    readonly TimelineControl timeline = new();
    readonly SidePanel side = new();
    // The backdrop takes its color from the still, but only once the still has settled.
    readonly System.Windows.Forms.Timer ambientTimer = new() { Interval = 350 };
    readonly System.Windows.Forms.Timer anchorTimer = new() { Interval = 250 };
    // The backdrop is rebuilt once a resize settles, not on every step of it.
    readonly System.Windows.Forms.Timer backdropTimer = new() { Interval = 150 };

    SegmentList segmentList => side.List;
    SegmentEditor editor => side.Editor;
    ExportBar exportBar => side.Export;

    CancellationTokenSource loadCts = new();
    CancellationTokenSource previewCts = new();
    CancellationTokenSource filmCts = new();
    CancellationTokenSource exportCts = new();
    CancellationTokenSource waveCts = new();
    CancellationTokenSource anchorCts = new();

    // The selected segment's own thumbnails, from its in frame to its out frame.
    Bitmap?[]? anchorStrip;
    AnchorPlan? anchorKey;
    IReadOnlyList<SubtitleTrack> subtitles = [];

    string? input;
    double duration;
    double fps;
    double aspect = 16 / 9d;
    bool exact;
    bool hasAudio;
    VideoColor sourceColor;
    bool previewUseLibplacebo;
    bool exporting;
    bool syncing;
    bool sized;
    bool layingOut;
    bool previewArmed;
    bool disposed;
    /// <summary>Between the start and the end of dragging the window's edge (or moving it).</summary>
    bool sizing;
    Size backdropSize;
    string? readoutTip;
    int loadGeneration;
    int previewGeneration;
    int waveGeneration;
    /// <summary>
    /// Off for now: reading the waveform demuxes the whole file, which on a large MKV means reading every byte of it.
    /// </summary>
    static readonly bool WaveformEnabled = false;
    /// <summary>The waveform read so far, while it is still being read (or paused for an export); otherwise null.</summary>
    List<float>? waveLevels;
    Task waveRead = Task.CompletedTask;

    /// <param name="checkForUpdates">Off for <c>--render</c>, which must not take the last update's result or go online.</param>
    /// <param name="settings">The saved settings, already applied to <see cref="Theme"/>.</param>
    /// <param name="places">Where windows' places are remembered; null remembers none.</param>
    internal MainForm(string? startupPath, bool checkForUpdates = true, AppSettings? settings = null, WindowPlaces? places = null)
    {
        this.places = places;
        memory = new WindowMemory(this, "Main", places);
        this.startupPath = startupPath;
        this.settings = settings ?? new AppSettings();
        Theme.Changed += OnThemeChanged;
        stills = new StillCapture(runner);
        filmstrip = new FilmstripService(runner, stills);
        player = new EditPlayer(runner, preview);
        Font = Theme.Ui(10);
        BackColor = Theme.Base;
        ForeColor = Theme.Text;
        Text = "VideoTrimmer";
        DoubleBuffered = true;
        StartPosition = FormStartPosition.CenterScreen;
        AutoScaleMode = AutoScaleMode.None;
        KeyPreview = true;
        AllowDrop = true;
        BuildUi();
        previewTimer.Tick += (_, _) => OnPreviewTick();
        accurateTimer.Tick += (_, _) => OnAccurateTick();
        ambientTimer.Tick += (_, _) => OnAmbientTick();
        anchorTimer.Tick += (_, _) => OnAnchorTick();
        backdropTimer.Tick += (_, _) =>
        {
            backdropTimer.Stop();
            if (!sizing) RebuildBackdrop();
        };
        filmTimer.Tick += (_, _) =>
        {
            filmTimer.Stop();
            var key = DesiredStrip();
            if (key != filmstrip.Current && key != filmstrip.Building)
                StartFilmstrip(key);
        };
        ShowIdle();
        if (checkForUpdates) StartUpdateChecks();
    }

    void BuildUi()
    {
        drop.OpenRequested += (_, _) => Browse();
        previewHost.Visible = false;
        previewHost.BackColor = Theme.WellBorder;
        previewHost.Padding = new Padding(1);
        preview.Dock = DockStyle.Fill;
        preview.BackColor = Theme.Well;
        preview.SizeMode = PictureBoxSizeMode.Zoom;
        preview.TabStop = false;
        previewHost.Controls.Add(preview);
        transport.Visible = false;
        timeline.Visible = false;
        timeline.ShowLane = WaveformEnabled;
        side.Visible = false;

        Controls.AddRange([topBar, drop, previewHost, transport, timeline, side, workStatus]);

        topBar.Open.Click += (_, _) => Browse();
        WireMenus();
        WireCaptionButtons();
        timeline.ValuesChanged += (_, _) => OnTimelineChanged();
        timeline.InteractionEnded += (_, _) => OnTimelineInteractionEnded();
        timeline.ViewChanged += (_, _) => OnViewChanged();
        timeline.MouseDown += (_, _) => StopPlayback();
        preview.MouseWheel += OnWheel;
        preview.MouseClick += (_, e) => { if (e.Button == MouseButtons.Left && timeline.HasMedia) TogglePlayback(); };

        transport.Play.Click += (_, _) => TogglePlayback();
        transport.Previous.Click += (_, _) => JumpCut(-1);
        transport.Next.Click += (_, _) => JumpCut(1);
        transport.Split.Click += (_, _) => SplitSegment();
        transport.NewSegment.Click += (_, _) => NewSegment();
        transport.ZoomIn.Click += (_, _) => timeline.ZoomBy(2);
        transport.ZoomOut.Click += (_, _) => timeline.ZoomBy(0.5);
        transport.Fit.Click += (_, _) => timeline.ZoomToSelection();
        player.FrameShown += frame =>
        {
            timeline.ShowPlaybackFrame(frame);
            UpdateReadout(frame);
        };
        player.Ended += OnPlaybackEnded;

        side.Reset.Click += (_, _) => ResetSegments();
        segmentList.SelectRequested += (_, click) => OnSegmentClicked(click);
        segmentList.RemoveRequested += (_, index) => RemoveSegment(index);

        editor.SetIn.Click += (_, _) => Edit(() => timeline.SetInToPlayhead());
        editor.SetOut.Click += (_, _) => Edit(() => timeline.SetOutToPlayhead());
        editor.InEarlier.Click += (_, _) => Edit(() => timeline.NudgeIn(-1));
        editor.InLater.Click += (_, _) => Edit(() => timeline.NudgeIn(1));
        editor.OutEarlier.Click += (_, _) => Edit(() => timeline.NudgeOut(-1));
        editor.OutLater.Click += (_, _) => Edit(() => timeline.NudgeOut(1));
        editor.InTime.Box.Leave += (_, _) => CommitIn(timecode: true);
        editor.InFrame.Box.Leave += (_, _) => CommitIn(timecode: false);
        editor.OutTime.Box.Leave += (_, _) => CommitOut(timecode: true);
        editor.OutFrame.Box.Leave += (_, _) => CommitOut(timecode: false);

        exportBar.ModePicked += ChooseExact;
        exportBar.Export.Click += (_, _) => Export();
        exportBar.Cancel.Click += (_, _) => CancelExport();
        exportBar.OptionsChanged += (_, _) => LayoutChrome();
        AcceptButton = exportBar.Export;
        CancelButton = exportBar.Cancel;
        ChooseExact(false);

        tips.SetToolTip(topBar.Open, "Open a video (Ctrl+O)");
        tips.SetToolTip(transport.Play, "Play the kept segments back to back, as the export will join them (Space)");
        tips.SetToolTip(transport.Previous, "Previous cut (,)");
        tips.SetToolTip(transport.Next, "Next cut (.)");
        tips.SetToolTip(transport.ZoomIn, "Zoom in (+ or Ctrl+wheel)");
        tips.SetToolTip(transport.ZoomOut, "Zoom out (− or Ctrl+wheel)");
        tips.SetToolTip(transport.Fit, "Fit the selection to the timeline; again to show the whole video (0)");
        tips.SetToolTip(transport.Split, "Split the segment under the playhead in two (S)");
        tips.SetToolTip(transport.NewSegment, "Start a new segment at the playhead (N)");
        tips.SetToolTip(side.Reset, "Throw away the segments and keep the whole video");
        tips.SetToolTip(editor.SetIn, "Set the in point to the current frame (I)");
        tips.SetToolTip(editor.SetOut, "Include the current frame and end here (O)");
        tips.SetToolTip(editor.InEarlier, "One frame earlier");
        tips.SetToolTip(editor.InLater, "One frame later");
        tips.SetToolTip(editor.OutEarlier, "One frame earlier");
        tips.SetToolTip(editor.OutLater, "One frame later");
        tips.SetToolTip(timeline, "Drag the handles to trim. Drag the highlighted span to slide it. Click another segment to edit it. Ctrl+wheel zooms; drag the bar on top to pan.");
        tips.SetToolTip(exportBar.Mode, ExportModeCopy.FastTitle + ": " + ExportModeCopy.FastExplanation + "\n" + ExportModeCopy.ExactTitle + ": " + ExportModeCopy.ExactBaseExplanation);
        tips.SetToolTip(exportBar.Quality, string.Join("\n", new[] { ExactQuality.High, ExactQuality.Balanced, ExactQuality.Small }
            .Select(quality => ExactExportPresets.Title(quality) + ": " + ExactExportPresets.Hint(quality))));
        tips.SetToolTip(exportBar.AudioOutput, ExactExportPresets.AudioHint());
        tips.SetToolTip(exportBar.Subtitles, "Draw a subtitle track into the picture, so it shows in every player.");
        tips.SetToolTip(exportBar.Format, "The container to save as. Fast copy rewraps the streams; Exact frames re-encodes them.");

        WireDrop(this);
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        if (sized) return;
        sized = true;
        WindowChrome.Merge(this);
        MinimumSize = new Size(S(980), S(700));
        Size = new Size(S(1320), S(860));
        if (!memory.Restore())
        {
            // On a small screen the usual size would run past the edges.
            var work = Screen.FromPoint(MousePosition).WorkingArea;
            Size = new Size(Math.Min(Width, work.Width), Math.Min(Height, work.Height));
            CenterToScreen();
        }

        LayoutChrome();
    }

    /// <summary>The window itself shows the backdrop in the gaps between its controls.</summary>
    protected override void OnPaintBackground(PaintEventArgs e)
    {
        Backdrop.Paint(e.Graphics, this);
        FocusRing.Paint(e.Graphics, this);
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        LayoutChrome();
        if (settings.Unreadable) SetStatus(SettingsUnreadable, StatusKind.Error);
        if (!string.IsNullOrWhiteSpace(startupPath))
            OpenPath(startupPath);
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        // The backdrop is stretched to the window, so every control's patch of it changes with the size.
        backdropTimer.Stop();
        backdropTimer.Start();
        topBar.SetMaximized(WindowState == FormWindowState.Maximized);
        LayoutChrome();
        Invalidate(true);
        QueueFilmstrip();
        QueueAnchor();
    }

    protected override void OnResizeBegin(EventArgs e)
    {
        sizing = true;
        base.OnResizeBegin(e);
    }

    protected override void OnResizeEnd(EventArgs e)
    {
        sizing = false;
        base.OnResizeEnd(e);
        // A move ends here too, and leaves the size as it was.
        if (ClientSize != backdropSize) RebuildBackdrop();
    }

    void RebuildBackdrop()
    {
        backdropTimer.Stop();
        backdropSize = ClientSize;
        Backdrop.Resize(ClientSize);
        Invalidate(true);
    }

    protected override void OnDpiChanged(DpiChangedEventArgs e)
    {
        base.OnDpiChanged(e);
        MinimumSize = new Size(S(980), S(700));
        LayoutChrome();
        QueueFilmstrip();
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (e.CloseReason != CloseReason.WindowsShutDown && !ConfirmDiscard())
        {
            e.Cancel = true;
            return;
        }

        StopPlayback();
        TryCancel(loadCts);
        TryCancel(previewCts);
        TryCancel(filmCts);
        TryCancel(exportCts);
        TryCancel(waveCts);
        TryCancel(anchorCts);
        StopUpdateChecks();
        base.OnFormClosing(e);
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        base.OnFormClosed(e);
        LaunchPendingUpdate();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && !disposed)
        {
            disposed = true;
            Theme.Changed -= OnThemeChanged;
            CancelAndDispose(loadCts);
            CancelAndDispose(previewCts);
            CancelAndDispose(filmCts);
            CancelAndDispose(exportCts);
            CancelAndDispose(waveCts);
            CancelAndDispose(anchorCts);
            previewTimer.Stop();
            accurateTimer.Stop();
            filmTimer.Stop();
            ambientTimer.Stop();
            anchorTimer.Stop();
            backdropTimer.Stop();
            ambientTimer.Dispose();
            anchorTimer.Dispose();
            backdropTimer.Dispose();
            preview.Image = null;
            player.Dispose();
            timeline.UseStrip(null, 0, 0);
            ClearPictures();
            previewTimer.Dispose();
            accurateTimer.Dispose();
            filmTimer.Dispose();
            tips.Dispose();
            updateTimer.Dispose();
            updateLifetime.Dispose();
        }

        base.Dispose(disposing);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == (Keys.Control | Keys.O))
        {
            if (!exporting) Browse();
            return true;
        }

        if (MenuShortcut(keyData)) return true;

        if (keyData == Keys.Escape && exporting)
        {
            CancelExport();
            return true;
        }

        if (keyData == Keys.F1)
        {
            ShowHelp();
            return true;
        }

        if (keyData == (Keys.Control | Keys.Oemcomma))
        {
            ShowPreferences();
            return true;
        }

        if (keyData == (Keys.Control | Keys.A) && ActiveControl is not TextBox && timeline.HasMedia && !exporting)
        {
            timeline.PickAll();
            return true;
        }

        if (ActiveControl is TextBox box)
        {
            if (keyData == Keys.Enter)
            {
                CommitBox(box);
                return true;
            }

            return base.ProcessCmdKey(ref msg, keyData);
        }

        if (!timeline.HasMedia || exporting)
            return base.ProcessCmdKey(ref msg, keyData);

        var code = keyData & Keys.KeyCode;
        var shift = (keyData & Keys.Shift) == Keys.Shift;
        var other = (keyData & ~(Keys.KeyCode | Keys.Shift)) != Keys.None;
        if (other) return base.ProcessCmdKey(ref msg, keyData);
        var second = timeline.FramesInOneSecond();
        switch (code)
        {
            case Keys.Space:
                TogglePlayback();
                return true;
            case Keys.Escape when player.IsPlaying:
                StopPlayback();
                return true;
            case Keys.Escape when timeline.ClearPicks():
                return true;
            case Keys.Oemcomma:
                JumpCut(-1);
                return true;
            case Keys.OemPeriod:
                JumpCut(1);
                return true;
            case Keys.Oemplus:
            case Keys.Add:
                timeline.ZoomBy(2);
                return true;
            case Keys.OemMinus:
            case Keys.Subtract:
                timeline.ZoomBy(0.5);
                return true;
            case Keys.D0:
            case Keys.NumPad0:
                timeline.ZoomToSelection();
                return true;
            case Keys.I:
                Edit(() => timeline.SetInToPlayhead());
                return true;
            case Keys.O:
                Edit(() => timeline.SetOutToPlayhead());
                return true;
            case Keys.Left:
                Edit(() => timeline.NudgePlayhead(shift ? -second : -1));
                return true;
            case Keys.Right:
                Edit(() => timeline.NudgePlayhead(shift ? second : 1));
                return true;
            case Keys.Home:
                Edit(() => timeline.JumpPlayheadToIn());
                return true;
            case Keys.End:
                Edit(() => timeline.JumpPlayheadToOut());
                return true;
            case Keys.OemOpenBrackets:
                Edit(() => timeline.NudgeNearestEdge(-1));
                return true;
            case Keys.OemCloseBrackets:
                Edit(() => timeline.NudgeNearestEdge(1));
                return true;
            case Keys.S:
                SplitSegment();
                return true;
            case Keys.N:
                NewSegment();
                return true;
            case Keys.Delete:
            case Keys.Back:
                RemoveSegment(timeline.ActiveIndex);
                return true;
            default:
                return base.ProcessCmdKey(ref msg, keyData);
        }
    }

    /// <summary>Stops playback, applies an edit or move, and refreshes the still.</summary>
    void Edit(Action change)
    {
        if (exporting) return;
        StopPlayback();
        change();
        SchedulePreview(true);
    }

    void LayoutChrome()
    {
        if (layingOut || !IsHandleCreated) return;
        layingOut = true;
        try
        {
            var loaded = timeline.HasMedia;
            var top = topBar.FullHeight;
            topBar.SetBounds(0, 0, ClientSize.Width, top);
            var bottom = ClientSize.Height - S(48);
            workStatus.SetBounds(0, bottom, ClientSize.Width, S(48));
            // The menus leave their own space below them, so what follows starts right under the bar.
            var pad = S(12);
            var gap = S(10);
            if (!loaded)
            {
                drop.SetBounds(pad, top, Math.Max(10, ClientSize.Width - pad * 2), Math.Max(10, bottom - top - pad));
                return;
            }

            // One glass sidebar on the right; the preview, the dock and the timeline stacked on the left.
            var sideWidth = S(352);
            var sideLeft = ClientSize.Width - pad - sideWidth;
            var mainWidth = Math.Max(S(320), sideLeft - pad - pad);
            var dockHeight = S(52);
            var timelineHeight = Math.Clamp((bottom - top) / 5, S(138), S(190));
            var timelineTop = bottom - pad - timelineHeight;
            var dockTop = timelineTop - gap - dockHeight;
            previewHost.SetBounds(pad, top, mainWidth, Math.Max(S(80), dockTop - gap - top));
            transport.SetBounds(pad, dockTop, mainWidth, dockHeight);
            timeline.SetBounds(pad, timelineTop, mainWidth, timelineHeight);
            side.SetBounds(sideLeft, top, sideWidth, Math.Max(S(200), bottom - pad - top));
            side.PerformLayout();
            // The readout's room changed with the dock.
            UpdateReadout(timeline.PlayheadFrame);
        }
        finally
        {
            LayoutToasts();
            layingOut = false;
        }
    }

    void WireDrop(Control control)
    {
        // WinForms delivers the drop to the child under the pointer, so every child shares one handler.
        control.AllowDrop = true;
        control.DragEnter += OnDragEnter;
        control.DragDrop += OnDragDrop;
        foreach (Control child in control.Controls)
            WireDrop(child);
    }

    void OnDragEnter(object? sender, DragEventArgs e)
    {
        var files = e.Data?.GetDataPresent(DataFormats.FileDrop) == true;
        e.Effect = files && !exporting ? DragDropEffects.Copy : DragDropEffects.None;
    }

    void OnDragDrop(object? sender, DragEventArgs e)
    {
        if (exporting) return;
        if (e.Data?.GetData(DataFormats.FileDrop) is string[] paths && paths.Length > 0 && ConfirmDiscard())
            OpenPath(paths[0]);
    }

    void OnWheel(object? sender, MouseEventArgs e)
    {
        if (!timeline.HasMedia || exporting) return;
        var step = (ModifierKeys & Keys.Shift) == Keys.Shift ? timeline.FramesInOneSecond() : 1;
        Edit(() => timeline.NudgePlayhead(e.Delta > 0 ? -step : step));
    }

    void Browse()
    {
        if (exporting || !ConfirmDiscard()) return;
        using var dialog = new OpenFileDialog { Filter = VideoFilter };
        if (input is not null)
        {
            dialog.FileName = Path.GetFileName(input);
            var directory = Path.GetDirectoryName(input);
            if (!string.IsNullOrEmpty(directory)) dialog.InitialDirectory = directory;
        }

        if (dialog.ShowDialog(this) == DialogResult.OK)
            LoadVideo(dialog.FileName);
    }

    async void LoadVideo(string path, PendingProject? project = null)
    {
        if (exporting)
        {
            SetStatus("Finish or cancel the export before opening another video.", StatusKind.Error);
            return;
        }

        if (!File.Exists(path))
        {
            SetStatus("File not found.", StatusKind.Error);
            return;
        }

        if (runner.Ffprobe is null)
        {
            SetStatus("The bundled FFprobe executable is missing. Please reinstall VideoTrimmer.", StatusKind.Error);
            return;
        }

        StopPlayback();
        ReplaceCts(ref loadCts);
        var token = loadCts.Token;
        var generation = ++loadGeneration;
        drop.Enabled = false;
        SetStatus("Reading metadata…", StatusKind.Busy);
        try
        {
            var media = await MediaProbe.ProbeAsync(runner, path, token);
            var useLibplacebo = media.Color.DolbyProfile > 0 && await HdrExport.SupportsPlaceboAsync(runner, token);
            _ = HdrExport.Filter(media.Color, useLibplacebo);
            if (generation != loadGeneration || IsDisposed) return;
            previewUseLibplacebo = useLibplacebo;
            ApplyMedia(path, media);
            if (project is not null) ApplyProject(project);
        }
        catch (OperationCanceledException)
        {
            // A newer file replaced this request.
        }
        catch (Exception ex)
        {
            if (generation != loadGeneration || IsDisposed) return;
            SetStatus("Could not read video: " + ex.Message, StatusKind.Error);
        }
        finally
        {
            if (generation == loadGeneration && !IsDisposed) drop.Enabled = true;
        }
    }

    void ApplyMedia(string path, MediaInfo media)
    {
        input = path;
        duration = media.Duration;
        fps = media.Fps;
        hasAudio = media.HasAudio;
        sourceColor = media.Color;
        aspect = media.Aspect > 0 ? media.Aspect : 16 / 9d;
        subtitles = media.Subtitles;
        timeline.Aspect = aspect;
        CancelPreviewJobs();
        ClearPictures();
        timeline.Locked = false;
        timeline.SetClip(media.Duration, media.Fps, media.Frames);
        projectPath = null;
        history.Reset(timeline.State);
        ShowTitle();
        topBar.Meta.Text = string.Format(CultureInfo.CurrentCulture, "{0}  ·  {1:0.###} fps  ·  {2:N0} frames{3}{4}",
            TimeMath.Format(media.Frames, media.Fps), media.Fps, media.Frames, media.HasAudio ? "" : "  ·  no audio",
            media.Subtitles.Count switch { 0 => "", 1 => "  ·  1 subtitle track", var n => $"  ·  {n} subtitle tracks" });
        tips.SetToolTip(topBar.Meta, topBar.Meta.Text);
        topBar.PerformLayout();
        drop.Visible = false;
        foreach (Control control in new Control[] { previewHost, transport, timeline, side })
            control.Visible = true;
        exportBar.SetSource(Path.GetExtension(path), media);
        ChooseExact(exact || media.Color.IsHdr);
        LayoutChrome();
        WriteBoxes();
        UpdateReadouts();
        SchedulePreview(true);
        StartFilmstrip(DesiredStrip());
        StartWaveform(path, media.Duration, media.HasAudio);
        SetStatus("Building the filmstrip…", StatusKind.Busy);
    }

    void OnTimelineChanged()
    {
        // Skip text-box churn while dragging; InteractionEnded writes the final values.
        if (!syncing && !timeline.IsDragging) WriteBoxes();
        if (!timeline.IsDragging) TrackEdit();
        UpdateReadouts();
        SchedulePreview(false);
        QueueAnchor();
    }

    void OnTimelineInteractionEnded()
    {
        if (!syncing) WriteBoxes();
        TrackEdit();
        SchedulePreview(accurate: true);
    }

    void OnViewChanged()
    {
        var zoom = timeline.Zoom;
        transport.ZoomLabel.Text = zoom < 1.05 ? "1×" : zoom < 10 ? $"{zoom:0.#}×" : $"{zoom:0}×";
        QueueFilmstrip();
        QueueAnchor();
    }

    void UpdateReadouts()
    {
        if (!timeline.HasMedia)
        {
            side.EditorTitle = "";
            side.EditorDetail = "";
            transport.Readout.Text = "";
            return;
        }

        var all = timeline.AllSegments;
        var kept = timeline.ExportSegments;
        var picks = timeline.PickedSegments;
        segmentList.SetSegments(all, timeline.ActiveIndex, timeline.Fps, timeline.PickedIndices);
        exportBar.SetSegmentCount(picks.Count > 0 ? picks.Count : kept.Count);
        // Keep the export action stable while the status strip reports progress.
        if (!exporting)
        {
            var exportText = picks.Count > 0 ? $"Export {picks.Count} selected…" : all.Count > 1 ? $"Export {all.Count} segments…" : "Export…";
            if (exportBar.Export.Text != exportText) exportBar.Export.Text = exportText;
        }

        var keptFrames = CutList.KeptFrames(kept);
        side.SegmentsDetail = picks.Count > 0
            ? $"{picks.Count} of {all.Count} selected  ·  {TimeMath.Format(picks.Sum(p => p.Length), timeline.Fps)}"
            : $"{all.Count} kept  ·  {TimeMath.Format(keptFrames, timeline.Fps)}";
        var frames = timeline.OutFrame - timeline.InFrame;
        var unit = frames == 1 ? "frame" : "frames";
        side.EditorTitle = $"Segment {timeline.ActiveIndex + 1}";
        side.EditorDetail = $"{TimeMath.Format(frames, timeline.Fps)}  ·  {frames:N0} {unit}";
        UpdateReadout(timeline.PlayheadFrame);
    }

    /// <summary>
    /// The playhead in the source, and where it lands in the export. When the dock is too narrow it drops the word
    /// "frame", then the edit position, rather than end in an ellipsis; the tooltip keeps the full text.
    /// </summary>
    void UpdateReadout(long frame)
    {
        var kept = timeline.ExportSegments;
        var edited = CutList.EditedFrame(kept, frame);
        var cut = kept.Any(segment => segment.Contains(frame)) ? "" : "   (cut)";
        var time = TimeMath.Format(frame, timeline.Fps);
        var edit = $"     Edit {TimeMath.Format(edited, timeline.Fps)} / {TimeMath.Format(CutList.KeptFrames(kept), timeline.Fps)}";
        var full = $"{time}  frame {frame:N0}{edit}{cut}";
        var room = transport.Readout.Width;
        var text = full;
        foreach (var shorter in new[] { $"{time}  {frame:N0}{edit}{cut}", $"{time}  {frame:N0}{cut}" })
        {
            if (room <= 0 || transport.Readout.MeasureWidth(text) <= room) break;
            text = shorter;
        }

        transport.Readout.Text = text;
        if (readoutTip != full)
        {
            readoutTip = full;
            tips.SetToolTip(transport.Readout, full);
        }
    }

    void WriteBoxes()
    {
        if (!timeline.HasMedia) return;
        SetBox(editor.InTime.Box, TimeMath.Format(timeline.InFrame, timeline.Fps));
        SetBox(editor.InFrame.Box, timeline.InFrame.ToString(CultureInfo.CurrentCulture));
        SetBox(editor.OutTime.Box, TimeMath.Format(timeline.OutFrame, timeline.Fps));
        SetBox(editor.OutFrame.Box, timeline.OutFrame.ToString(CultureInfo.CurrentCulture));
    }

    static void SetBox(TextBox box, string value)
    {
        if (box.Text != value) box.Text = value;
    }

    void CommitBox(TextBox box)
    {
        if (box == editor.InTime.Box) CommitIn(true);
        else if (box == editor.InFrame.Box) CommitIn(false);
        else if (box == editor.OutTime.Box) CommitOut(true);
        else if (box == editor.OutFrame.Box) CommitOut(false);
    }

    void CommitIn(bool timecode)
    {
        if (syncing || exporting || !timeline.HasMedia) return;
        if (!TryRead(timecode ? editor.InTime.Box : editor.InFrame.Box, timecode, out var frame))
        {
            WriteBoxes();
            return;
        }

        StopPlayback();
        syncing = true;
        timeline.SetInFrame(frame, followPlayhead: true);
        WriteBoxes();
        syncing = false;
        SchedulePreview(true);
    }

    void CommitOut(bool timecode)
    {
        if (syncing || exporting || !timeline.HasMedia) return;
        if (!TryRead(timecode ? editor.OutTime.Box : editor.OutFrame.Box, timecode, out var frame))
        {
            WriteBoxes();
            return;
        }

        StopPlayback();
        syncing = true;
        timeline.SetOutFrame(frame, followPlayhead: true);
        WriteBoxes();
        syncing = false;
        SchedulePreview(true);
    }

    bool TryRead(TextBox box, bool timecode, out long frame)
    {
        if (timecode) return TimeMath.TryParse(box.Text, timeline.Fps, out frame);
        return long.TryParse(box.Text.Trim(), NumberStyles.Integer, CultureInfo.CurrentCulture, out frame);
    }

    void ChooseExact(bool value)
    {
        if (exporting) return;
        exact = value || (timeline.HasMedia && sourceColor.IsHdr) || exportBar.ExactOptions.Size != ExportSize.Source;
        exportBar.SetMode(exact);
        LayoutChrome();
    }

    void TogglePlayback()
    {
        if (!timeline.HasMedia || exporting || input is null) return;
        if (player.IsPlaying)
        {
            StopPlayback();
            return;
        }

        StartPlayback(timeline.PlayheadFrame);
    }

    void StartPlayback(long frame)
    {
        if (input is null) return;
        previewTimer.Stop();
        accurateTimer.Stop();
        previewArmed = false;
        ReplaceCts(ref previewCts);
        previewGeneration++;
        var width = Math.Clamp(preview.ClientSize.Width, 320, 960) & ~3;
        var height = Math.Max(2, (int)Math.Round(width / aspect / 2) * 2);
        if (player.Play(input, timeline.ExportSegments, timeline.Fps, frame, new Size(width, height), hasAudio, sourceColor, previewUseLibplacebo))
        {
            transport.SetPlaying(true);
            SetStatus("Playing the edit. Space pauses; , and . jump between cuts.", StatusKind.Info);
        }
    }

    void StopPlayback()
    {
        if (player.IsPlaying) player.Stop();
    }

    void OnPlaybackEnded(PlaybackEnd end, string? error)
    {
        transport.SetPlaying(false);
        if (IsDisposed) return;
        if (end == PlaybackEnd.Failed) SetStatus("Playback stopped: " + error, StatusKind.Error);
        else if (end == PlaybackEnd.Finished) SetStatus("End of the edit.", StatusKind.Info);
        else SetStatus(ReadyHint, StatusKind.Info);
        // Playback moved the playhead quietly; bring the still and the readouts up to date.
        UpdateReadouts();
        SchedulePreview(true);
    }

    /// <summary>
    /// Previous or next cut. While playing, it skips between the joins of the edit; while paused, it also stops at
    /// each segment's out point so both sides of every cut can be checked.
    /// </summary>
    void JumpCut(int direction)
    {
        if (!timeline.HasMedia || exporting) return;
        var playing = player.IsPlaying;
        var from = timeline.PlayheadFrame;
        // Going back from just after a join goes to the join before it, not the one just passed.
        if (direction < 0 && playing) from -= (long)Math.Round(timeline.Fps * 0.75);
        var target = timeline.CutAfter(from, direction, startsOnly: playing);
        if (target is null)
        {
            SetStatus(direction > 0 ? "No more cuts after this point." : "No more cuts before this point.", StatusKind.Info);
            return;
        }

        if (playing)
        {
            StartPlayback(target.Value);
            return;
        }

        timeline.SetPlayhead(target.Value);
        SchedulePreview(true);
    }

    void SchedulePreview(bool accurate)
    {
        if (!timeline.HasMedia || IsDisposed || player.IsPlaying) return;
        if (accurate)
        {
            accurateTimer.Stop();
            accurateTimer.Start();
        }

        if (previewArmed) return;
        previewArmed = true;
        previewTimer.Stop();
        previewTimer.Start();
    }

    void OnPreviewTick()
    {
        previewTimer.Stop();
        previewArmed = false;
        if (!timeline.HasMedia || IsDisposed || player.IsPlaying) return;
        _ = GrabPreviewAsync(timeline.PlayheadFrame, accurate: false);
    }

    void OnAccurateTick()
    {
        accurateTimer.Stop();
        if (!timeline.HasMedia || IsDisposed || player.IsPlaying) return;
        _ = GrabPreviewAsync(timeline.PlayheadFrame, accurate: true);
    }

    async Task GrabPreviewAsync(long frame, bool accurate)
    {
        if (!timeline.HasMedia || runner.Ffmpeg is null || input is null || IsDisposed) return;
        var width = PreviewWidth();
        if (stills.Cache.TryGet(frame, width, accurate, out var cached) && cached is not null)
        {
            ShowPreview(cached);
            return;
        }

        ReplaceCts(ref previewCts);
        var token = previewCts.Token;
        var generation = ++previewGeneration;
        Bitmap? bitmap = null;
        try
        {
            bitmap = await stills.CaptureAsync(input, duration, timeline.SeekTime(frame), accurate, "scale=" + width + ":-2", accurate ? 2 : 3, token, sourceColor, previewUseLibplacebo);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        if (bitmap is null || generation != previewGeneration || IsDisposed)
        {
            bitmap?.Dispose();
            return;
        }

        ShowPreview(bitmap);
        stills.Cache.Put(frame, width, bitmap, accurate);
    }

    void ShowPreview(Bitmap bitmap)
    {
        // A still that lands after playback started must not cover the playing frames.
        if (IsDisposed || player.IsPlaying) return;
        preview.Image = bitmap;
        stills.Cache.SetShown(bitmap);
        ambientTimer.Stop();
        ambientTimer.Start();
    }

    /// <summary>
    /// Tints the window from the still on screen. It waits for the still to settle and skips playback and drags,
    /// because a new backdrop repaints every control.
    /// </summary>
    void OnAmbientTick()
    {
        ambientTimer.Stop();
        if (IsDisposed || preview.Image is null) return;
        if (player.IsPlaying || timeline.IsDragging)
        {
            ambientTimer.Start();
            return;
        }

        Backdrop.SetFrame(preview.Image, ClientSize);
        backdropSize = ClientSize;
        Invalidate(true);
    }

    int PreviewWidth()
    {
        var width = Math.Clamp(preview.ClientSize.Width, 320, 1600);
        if (width % 2 == 1) width--;
        return width;
    }

    void QueueFilmstrip()
    {
        if (!timeline.HasMedia || exporting || IsDisposed) return;
        var key = DesiredStrip();
        if (key == filmstrip.Current || key == filmstrip.Building) return;
        if (filmstrip.TryShowCached(timeline, key)) return;
        filmTimer.Stop();
        filmTimer.Start();
    }

    /// <summary>Enough thumbnails to fill the timeline's width, for the frames it shows now.</summary>
    StripKey DesiredStrip()
    {
        // One thumbnail per uncropped tile: a slot no wider than the picture never crops it top and bottom.
        // The strip is a whole number of tiles, so it usually runs a little past the right edge, where the last tile is clipped.
        var tiles = timeline.FilmWidth / timeline.TileWidth;
        var count = Math.Clamp((int)Math.Ceiling(tiles), 1, 48);
        var start = timeline.VisibleStart;
        var visible = Math.Max(1, timeline.VisibleEnd - start);
        return new StripKey(count, start, start + Math.Max(1, (long)Math.Round(visible * (count / tiles))));
    }

    void StartFilmstrip(StripKey key)
    {
        if (input is null) return;
        ReplaceCts(ref filmCts);
        filmstrip.Start(
            this,
            timeline,
            input,
            duration,
            key,
            filmCts.Token,
            onProgress: (filled, total) =>
            {
                if (exporting || player.IsPlaying) return;
                SetStatus($"Building the filmstrip… {filled}/{total}", StatusKind.Busy);
                workStatus.Progress = total > 0 ? (double)filled / total : -1;
            },
            onCompleted: (any, failure) =>
            {
                if (exporting || player.IsPlaying) return;
                SetStatus(any ? ReadyHint : failure, any ? StatusKind.Info : StatusKind.Error);
            },
            isExporting: () => exporting, sourceColor, previewUseLibplacebo);
    }

    /// <summary>Asks for the selected segment's own thumbnails once the edit or the view has settled.</summary>
    void QueueAnchor()
    {
        if (!timeline.HasMedia || IsDisposed) return;
        anchorTimer.Stop();
        anchorTimer.Start();
    }

    void OnAnchorTick()
    {
        anchorTimer.Stop();
        if (!timeline.HasMedia || IsDisposed || input is null || runner.Ffmpeg is null || exporting) return;
        if (timeline.IsDragging)
        {
            anchorTimer.Start();
            return;
        }

        var want = timeline.AnchorRequest;
        if (want == anchorKey) return;
        anchorKey = want;
        ReplaceCts(ref anchorCts);
        if (want is { } request) _ = BuildAnchorAsync(input, request, timeline.ThumbHeight, anchorCts.Token);
        else ShowAnchor(null, null);
    }

    /// <summary>
    /// The tiles pinned to the handles show the segment's in and out frames, so the strip shows where the cut lands.
    /// They use the same quick seek as the regular strip: seeking after the input would decode the file from its start.
    /// </summary>
    async Task BuildAnchorAsync(string path, AnchorPlan request, int height, CancellationToken token)
    {
        var slots = new Bitmap?[request.Count];
        using var gate = new SemaphoreSlim(3);
        try
        {
            await Task.WhenAll(Enumerable.Range(0, request.Count).Select(async i =>
            {
                await gate.WaitAsync(token);
                try
                {
                    var time = timeline.SeekTime(request.FrameAt(i));
                    // The probed length can run a little past the last real frame; step back rather than leave a hole.
                    slots[i] = await stills.CaptureAsync(path, duration, time, accurate: false, "scale=-2:" + height, 5, token, sourceColor, previewUseLibplacebo)
                        ?? await stills.CaptureAsync(path, duration, Math.Max(0, time - 0.5), accurate: false, "scale=-2:" + height, 5, token, sourceColor, previewUseLibplacebo);
                }
                finally
                {
                    gate.Release();
                }
            }));
        }
        catch (OperationCanceledException)
        {
            // The segment or the view changed again.
        }

        if (token.IsCancellationRequested || IsDisposed || anchorKey != request)
        {
            foreach (var bitmap in slots) bitmap?.Dispose();
            return;
        }

        ShowAnchor(slots, request);
    }

    void ShowAnchor(Bitmap?[]? slots, AnchorPlan? plan)
    {
        var old = anchorStrip;
        anchorStrip = slots;
        timeline.UseAnchor(slots, plan);
        if (old is null) return;
        foreach (var bitmap in old) bitmap?.Dispose();
    }

    void CancelPreviewJobs()
    {
        StopPlayback();
        ReplaceCts(ref previewCts);
        ReplaceCts(ref filmCts);
        ReplaceCts(ref anchorCts);
        anchorTimer.Stop();
        previewGeneration++;
        filmstrip.InvalidateJobs();
        previewTimer.Stop();
        accurateTimer.Stop();
        filmTimer.Stop();
        previewArmed = false;
    }

    void ClearPictures()
    {
        preview.Image = null;
        stills.Cache.SetShown(null);
        stills.Clear();
        filmstrip.Clear(timeline);
        anchorKey = null;
        ShowAnchor(null, null);
    }

    async void Export()
    {
        if (exporting || !timeline.HasMedia || input is null) return;
        if (runner.Ffmpeg is null)
        {
            SetStatus("FFmpeg is required. See README.md.", StatusKind.Error);
            return;
        }

        StopPlayback();
        // A multi-selection in the list limits the export to those segments.
        // Separate files follow the segments as drawn, even ones that touch (splitting a video into parts).
        // A stitched export joins touching segments, since that changes nothing in the result.
        var picks = timeline.PickedSegments;
        var pieces = picks.Count > 0 ? picks : timeline.AllSegments;
        var separate = false;
        if (pieces.Count > 1)
        {
            var choice = AskSeparateFiles(pieces.Count);
            if (choice is null) return;
            separate = choice.Value;
        }

        var segments = separate ? pieces : CutList.Normalize(pieces, timeline.TotalFrames);

        // The format is chosen in the Export panel; the dialog only names the file.
        var format = exportBar.OutputFormat;
        var extension = OutputFormats.Extension(format, Path.GetExtension(input));
        using var dialog = new SaveFileDialog
        {
            FileName = Path.GetFileNameWithoutExtension(input) + (separate ? "_part" : "_trimmed") + extension,
            Filter = format == OutputFormat.Source ? "Same container|*" : $"{OutputFormats.Name(format)} video|*{extension}",
            InitialDirectory = Path.GetDirectoryName(input) ?? "",
            Title = separate ? $"Name the files — the {segments.Count} segments are saved as name_01, name_02, …" : "Save the trimmed video",
            // Separate files get numbered names, so the chosen name itself is never written.
            OverwritePrompt = !separate,
        };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        var output = dialog.FileName;
        // A different extension typed in the dialog would quietly change the format, so the chosen one is kept.
        if (format != OutputFormat.Source) output = OutputFormats.SaveName(output, extension);
        // The dialog asked about the name as typed, not the one with the extension fixed.
        if (!separate && output != dialog.FileName && File.Exists(output) && MessageBox.Show(this,
                $"{Path.GetFileName(output)} already exists.\n\nReplace it?",
                "VideoTrimmer", MessageBoxButtons.OKCancel, MessageBoxIcon.Warning, "Replace") != DialogResult.OK) return;
        var remux = Remux.For(input, output, subtitles);
        var outputs = separate ? ExportService.SeparateOutputs(output, segments.Count) : [output];
        if (outputs.Any(path => string.Equals(Path.GetFullPath(path), Path.GetFullPath(input), StringComparison.OrdinalIgnoreCase)))
        {
            SetStatus("Choose a different file from the video you are trimming.", StatusKind.Error);
            return;
        }

        var existing = separate ? outputs.Where(File.Exists).ToList() : [];
        if (existing.Count > 0 && MessageBox.Show(this,
                $"{existing.Count} of these files already exist and will be replaced, starting with {Path.GetFileName(existing[0])}.\n\nReplace them?",
                "VideoTrimmer", MessageBoxButtons.OKCancel, MessageBoxIcon.Warning, "Replace") != DialogResult.OK) return;

        ReplaceCts(ref exportCts);
        var token = exportCts.Token;
        var mode = sourceColor.IsHdr ? "Tone-mapping HDR to SDR · Stereo AAC" : exact ? "Encoding exact frames · Stereo AAC" : "Copying video · Stereo AAC";
        if (exact && exportBar.ExactOptions.BurnSubtitles is not null) mode += " with subtitles";
        if (segments.Count > 1) mode += $" of {segments.Count} segments";
        exporting = true;
        ClearExportToasts();
        PauseWaveform();
        timeline.Locked = true;
        exportBar.SetBusy(true);
        exportBar.Export.Text = "Exporting…";
        workStatus.Progress = -1;
        LayoutChrome();
        SetStatus(mode + "…", StatusKind.Busy);
        var exactOptions = exportBar.ExactOptions;
        ExportPlan? plan = null;
        string? activeOutput = null;
        try
        {
            if (exactOptions.Color.DolbyProfile > 0)
            {
                SetStatus("Checking Dolby Vision tone mapping…", StatusKind.Busy);
                exactOptions = exactOptions with { UseLibplacebo = await HdrExport.SupportsPlaceboAsync(runner, token) };
                _ = HdrExport.Filter(exactOptions.Color, exactOptions.UseLibplacebo);
            }
            plan = separate
                ? ExportService.PlanSeparate(input, output, segments, timeline.Fps, exact, exactOptions, remux)
                : ExportService.Plan(input, output, segments, timeline.Fps, hasAudio, exact, exactOptions, remux);
            if (plan.WorkDirectory is not null)
            {
                var work = Directory.CreateDirectory(plan.WorkDirectory);
                work.Attributes |= FileAttributes.Hidden;
                File.WriteAllText(plan.ListFile!, plan.ListText);
            }

            var totalWeight = Math.Max(0.001, plan.Steps.Sum(step => step.Weight));
            var done = 0.0;
            for (var i = 0; i < plan.Steps.Count; i++)
            {
                var step = plan.Steps[i];
                var before = done;
                var phase = separate ? $"Saving segment {i + 1} of {plan.Steps.Count}"
                    : plan.Steps.Count == 1 ? mode
                    : i < plan.Steps.Count - 1 ? $"Copying segment {i + 1} of {plan.Steps.Count - 1}" : "Joining segments";
                var progress = new Progress<TimeSpan>(elapsed =>
                {
                    if (!exporting || IsDisposed) return;
                    var within = Math.Clamp(elapsed.TotalSeconds / Math.Max(0.001, step.Seconds), 0, 1);
                    var fraction = Math.Clamp((before + within * step.Weight) / totalWeight, 0, 1);
                    SetStatus(phase + "…", StatusKind.Busy);
                    workStatus.Progress = fraction;
                });
                SetStatus(phase + "…", StatusKind.Busy);
                activeOutput = outputs.Contains(step.Arguments[^1]) ? step.Arguments[^1] : null;
                await runner.RunAsync(runner.Ffmpeg, step.Arguments, token, progress, timeline.Fps);
                activeOutput = null;
                done += step.Weight;
            }

            SetStatus(separate ? $"Saved {outputs.Count} files: {Path.GetFileName(outputs[0])} … {Path.GetFileName(outputs[^1])} in {Path.GetDirectoryName(outputs[0])}" : "Saved: " + output, StatusKind.Good, fromExport: true);
        }
        catch (OperationCanceledException)
        {
            // A preflight failure must not delete existing files that FFmpeg never opened.
            if (activeOutput is not null) ExportService.TryDelete(activeOutput);
            if (!IsDisposed) SetStatus("Export canceled.", StatusKind.Info);
        }
        catch (Exception ex)
        {
            if (activeOutput is not null) ExportService.TryDelete(activeOutput);
            if (!IsDisposed)
            {
                // A change of container fails when a stream cannot go into the new one; say what to do about it.
                var hint = remux is null ? "" : ExportModeCopy.ConvertFailedHint(OutputFormats.Name(format), exact);
                SetStatus("Export failed: " + ex.Message + (hint.Length > 0 ? "\n\n" + hint : ""), StatusKind.Error, fromExport: true);
            }
        }
        finally
        {
            ExportService.TryDeleteDirectory(plan?.WorkDirectory);
            exporting = false;
            timeline.Locked = false;
            if (!IsDisposed)
            {
                exportBar.SetBusy(false);
                if (workStatus.Busy) ShowIdle();
                UpdateReadouts();
                LayoutChrome();
                ResumeWaveform();
            }
        }
    }

    /// <summary>
    /// With several segments, asks whether to join them into one file or save each as its own file.
    /// Returns null when the user cancels.
    /// </summary>
    bool? AskSeparateFiles(int count)
    {
        using var card = SeparateFilesCard(count);
        return card.ShowDialog(this) switch
        {
            DialogResult.Yes => false,
            DialogResult.No => true,
            _ => null,
        };
    }

    static GlassCard SeparateFilesCard(int count)
    {
        var card = new GlassCard($"Export {count} segments");
        card.AddText("How should the segments be saved?");
        card.AddText("One video: join the segments in order into a single file, as Play shows them.");
        card.AddText($"{count} separate files: each segment becomes its own file, numbered _01, _02, …");
        card.AddButton("Cancel", DialogResult.Cancel, cancels: true);
        card.AddButton($"{count} separate files", DialogResult.No);
        card.AddButton("One video", DialogResult.Yes, ButtonKind.Primary);
        return card;
    }

    void CancelExport()
    {
        if (!exporting) return;
        exportCts.Cancel();
    }

    /// <summary>
    /// A click in the segment list: plain selects one segment to edit, Ctrl adds or removes one from the selection,
    /// Shift selects a range. A selection of two or more is what Export saves.
    /// </summary>
    void OnSegmentClicked(SegmentClick click)
    {
        if (!timeline.HasMedia || exporting) return;
        StopPlayback();
        if (click.Modifiers.HasFlag(Keys.Shift)) timeline.PickRange(click.Index);
        else if (click.Modifiers.HasFlag(Keys.Control)) timeline.TogglePick(click.Index);
        else if (timeline.SelectSegment(click.Index)) SchedulePreview(true);
        var picks = timeline.PickedSegments.Count;
        if (picks > 0) SetStatus($"{picks} segments selected. Export saves just these; click a segment or press Esc to clear.", StatusKind.Info);
    }

    void SplitSegment()
    {
        if (!timeline.HasMedia || exporting) return;
        StopPlayback();
        if (timeline.SplitAtPlayhead())
            SetStatus("Split. Drag a handle to open a gap, or select a piece and press Delete to cut it.", StatusKind.Info);
        else
            SetStatus("Move the playhead inside a segment (not on its edge) to split it.", StatusKind.Info);
    }

    void NewSegment()
    {
        if (!timeline.HasMedia || exporting) return;
        StopPlayback();
        if (timeline.NewSegmentAtPlayhead())
        {
            SetStatus("New segment. Set its out point with O or drag its handle.", StatusKind.Info);
            SchedulePreview(true);
        }
        else
        {
            SetStatus("The whole video is already kept. Split a segment or trim one to make room.", StatusKind.Info);
        }
    }

    void RemoveSegment(int index)
    {
        if (!timeline.HasMedia || exporting) return;
        StopPlayback();
        if (timeline.RemoveSegment(index))
        {
            SetStatus("Segment removed.", StatusKind.Info);
            SchedulePreview(true);
        }
        else
        {
            SetStatus("The last segment can't be removed — trim it instead.", StatusKind.Info);
        }
    }

    void ResetSegments()
    {
        if (!timeline.HasMedia || exporting) return;
        if (timeline.AllSegments.Count > 1 && MessageBox.Show(this, "Remove every segment and keep the whole video?", "VideoTrimmer",
                MessageBoxButtons.OKCancel, MessageBoxIcon.Question, "Remove") != DialogResult.OK) return;
        StopPlayback();
        timeline.ResetSegments();
        WriteBoxes();
        SetStatus("Keeping the whole video.", StatusKind.Info);
    }

    /// <summary>Reads the audio once and draws it as the waveform under the filmstrip.</summary>
    void StartWaveform(string path, double length, bool audio)
    {
        ReplaceCts(ref waveCts);
        ++waveGeneration;
        waveLevels = WaveformEnabled && runner.Ffmpeg is not null && audio ? [] : null;
        waveRead = ReadWaveform(path, length);
    }

    /// <summary>
    /// Reading the waveform demuxes the whole file, so it stops while an export runs rather than compete for the disk.
    /// What was read is kept; <see cref="ResumeWaveform"/> continues from there.
    /// </summary>
    void PauseWaveform()
    {
        if (waveLevels is null) return;
        ++waveGeneration;
        TryCancel(waveCts);
        timeline.LaneNote = "Audio waveform paused while exporting";
        timeline.Invalidate();
    }

    async void ResumeWaveform()
    {
        if (waveLevels is null || input is null) return;
        var generation = waveGeneration;
        // The paused read may still be finishing its last window; let it settle before reading on from its end.
        try { await waveRead; } catch { }
        if (generation != waveGeneration || IsDisposed || exporting) return;
        ReplaceCts(ref waveCts);
        waveRead = ReadWaveform(input, duration);
    }

    async Task ReadWaveform(string path, double length)
    {
        var levels = waveLevels;
        if (levels is null) return;
        var generation = ++waveGeneration;
        var token = waveCts.Token;
        bool Current() => generation == waveGeneration && !IsDisposed;
        void Note(string text)
        {
            if (!Current()) return;
            timeline.LaneNote = text;
            timeline.Invalidate();
        }

        try
        {
            Note("Reading audio…");
            var progress = new Progress<double>(p => Note($"Reading audio… {p:P0}"));
            await Task.Run(() => AudioWaveform.ReadEnvelopeAsync(runner, path, length, levels, progress, token), token);
            if (!Current()) return;
            waveLevels = null;
            // Progress reports are still queued on the UI thread; clear the note behind them.
            BeginInvoke(() => Note(""));
            timeline.SetEnvelope(levels.ToArray());
        }
        catch (OperationCanceledException)
        {
            // A newer file replaced this one, an export paused it, or the app is closing.
        }
        catch (Exception)
        {
            if (Current()) waveLevels = null;
            Note("No waveform for this audio");
        }
    }

    static void ReplaceCts(ref CancellationTokenSource cts)
    {
        var previous = cts;
        cts = new CancellationTokenSource();
        CancelAndDispose(previous);
    }

    static void TryCancel(CancellationTokenSource cts)
    {
        try { cts.Cancel(); }
        catch (ObjectDisposedException) { }
    }

    static void CancelAndDispose(CancellationTokenSource cts)
    {
        TryCancel(cts);
        try { cts.Dispose(); }
        catch (ObjectDisposedException) { }
    }

    /// <summary>
    /// Work under way and hints go in the strip along the bottom. Results and problems are toasts instead, never both.
    /// </summary>
    /// <param name="fromExport">The end of an export. It stays until dismissed, as exports often finish with nobody watching.</param>
    void SetStatus(string text, StatusKind kind, bool fromExport = false)
    {
        if (kind is StatusKind.Good or StatusKind.Error)
        {
            ShowToast(text, warning: kind == StatusKind.Error, fromExport);
            // What the strip said before is over, unless it is still counting an export or the filmstrip.
            if (!exporting && filmstrip.Building is null) ShowIdle();
            return;
        }

        WriteStrip(text, kind);
    }

    void WriteStrip(string text, StatusKind kind)
    {
        workStatus.SetStatus(text, kind);
        // The bar shortens a long message; the tooltip has all of it.
        tips.SetToolTip(workStatus.Message, text);
    }

    void ShowIdle()
    {
        // Not news but a lasting state, so it stays in the strip.
        if (runner.Ffmpeg is null || runner.Ffprobe is null)
            WriteStrip("FFmpeg not found — install it or place ffmpeg.exe and ffprobe.exe beside this app.", StatusKind.Error);
        else
            WriteStrip(ReadyHint, StatusKind.Info);
    }

    const int MaxToasts = 3;
    readonly List<(Toast Toast, bool FromExport)> toasts = new();

    /// <summary>Shows news over the bottom right of the picture. The same news again replaces the toast it is already in.</summary>
    void ShowToast(string text, bool warning = false, bool fromExport = false)
    {
        if (toasts.Find(shown => shown.Toast.AccessibleName == text).Toast is { } same) RemoveToast(same);
        while (toasts.Count >= MaxToasts)
            RemoveToast((toasts.Find(shown => !shown.Toast.StaysUntilDismissed).Toast ?? toasts[0].Toast));
        var toast = new Toast(text, warning, sticky: fromExport);
        toast.Dismissed += RemoveToast;
        toasts.Add((toast, fromExport));
        WireDrop(toast);
        Controls.Add(toast);
        toast.BringToFront();
        LayoutToasts();
        toast.Announce();
    }

    void RemoveToast(Toast toast)
    {
        // The keyboard goes back to the timeline rather than on to a text box, where the editing keys would type.
        if (toast.ContainsFocus && timeline.Visible) timeline.Focus();
        toasts.RemoveAll(shown => shown.Toast == toast);
        Controls.Remove(toast);
        LayoutToasts();
        // It may be inside its own close button's click.
        if (IsHandleCreated) BeginInvoke(toast.Dispose);
        else toast.Dispose();
    }

    /// <summary>A new export makes the last one's result old news.</summary>
    void ClearExportToasts()
    {
        foreach (var (toast, _) in toasts.Where(shown => shown.FromExport).ToList()) RemoveToast(toast);
    }

    /// <summary>
    /// Newest at the bottom, 8 apart. They sit in the corner of the picture, not of the window, where they would cover
    /// Export and its Cancel.
    /// </summary>
    void LayoutToasts()
    {
        if (!IsHandleCreated || toasts.Count == 0) return;
        var area = timeline.HasMedia ? previewHost.Bounds : drop.Bounds;
        var width = Math.Min(S(380), area.Width - S(32));
        var bottom = area.Bottom - S(16);
        foreach (var (toast, _) in Enumerable.Reverse(toasts))
        {
            var height = toast.Arrange(width);
            toast.SetBounds(area.Right - S(16) - width, bottom - height, width, height);
            bottom = toast.Top - S(8);
        }
    }

    void ShowShortcuts()
    {
        using var dialog = new ShortcutsDialog(places);
        dialog.ShowDialog(this);
    }

    const string SettingsUnreadable = "VideoTrimmer couldn't read your saved preferences, so it opened with its usual look. They are safe: open Preferences to try again.";

    void ShowPreferences()
    {
        // Another program was using the file as VideoTrimmer started, so what was saved isn't showing yet.
        if (settings.Recover())
        {
            Theme.Apply(settings.DarkTheme, settings.Accent);
            if (toasts.Find(shown => shown.Toast.AccessibleName == SettingsUnreadable).Toast is { } warning) RemoveToast(warning);
        }

        using var dialog = new PreferencesDialog(settings, places);
        if (dialog.ShowDialog(this) == DialogResult.OK && !settings.Save())
            SetStatus("The preferences couldn't be saved, so they last only until VideoTrimmer closes.", StatusKind.Error);
    }

    /// <summary>
    /// Follows a switch of theme or accent: the controls' own colors, the frame Windows draws, and the backdrop, which is
    /// built on the theme's base. Cached brushes rebuild themselves.
    /// </summary>
    void OnThemeChanged()
    {
        if (IsDisposed) return;
        Theme.Recolor(this);
        if (IsHandleCreated) WindowChrome.Colors(this);
        backdropSize = ClientSize;
        Backdrop.Resize(ClientSize);
        Invalidate(true);
    }

    int S(int logical) => LogicalToDeviceUnits(logical);
}
