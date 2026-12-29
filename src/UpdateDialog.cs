using System.Net;

namespace VideoTrimmer;

/// <summary>What the update window says in one state. Its texts are the same in every Warm Butter app.</summary>
/// <param name="Dismiss">The button that Esc and the title's close button press.</param>
/// <param name="Action">The main button, or null when there is nothing to agree to.</param>
/// <param name="Other">A quiet button before the others, such as Cancel download.</param>
/// <param name="Notes">The release's page, for the Release notes button.</param>
/// <param name="Progress">0 to 1, or below 0 while the amount isn't known; null shows no progress.</param>
sealed record UpdateNotice(string Title, string Heading, string Body, string Dismiss = "Close", string? Action = null, string? Other = null, string? Notes = null, double? Progress = null)
{
    const string CheckTitle = "Check for Updates";
    const string AvailableTitle = "Update available";
    const string ReadyTitle = "Update ready";

    /// <summary>The question can come up by itself, when a download ends, so a key meant for the video must not agree to it.</summary>
    public bool FocusDismiss { get; init; }

    public static UpdateNotice Checking() => new(CheckTitle, "Checking for updates…", "", "Cancel", Progress: -1);

    public static UpdateNotice UpToDate(string current, string notes) =>
        new(CheckTitle, "VideoTrimmer is up to date", $"You have VideoTrimmer {current}.", Notes: notes);

    /// <summary>Says why there is no answer, and what to do, in plain words.</summary>
    public static UpdateNotice CheckFailed(Exception error) => new(CheckTitle, "VideoTrimmer couldn't check for updates", error switch
    {
        HttpRequestException { StatusCode: HttpStatusCode.Forbidden or HttpStatusCode.TooManyRequests } =>
            $"GitHub is limiting how often this computer can ask. Try again in an hour, or see the releases at {UpdateService.Releases}.",
        HttpRequestException { StatusCode: HttpStatusCode.NotFound } => $"GitHub didn't find a VideoTrimmer release. See {UpdateService.Releases}.",
        HttpRequestException { StatusCode: { } code } => $"GitHub answered with an error ({(int)code}). Try again later, or see the releases at {UpdateService.Releases}.",
        HttpRequestException or TaskCanceledException => "GitHub couldn't be reached. Check the internet connection and try again.",
        InvalidDataException => $"{error.Message} Try again later, or see the releases at {UpdateService.Releases}.",
        _ => $"GitHub's answer couldn't be read. Try again later, or see the releases at {UpdateService.Releases}.",
    });

    public static UpdateNotice Available(AvailableUpdate update, string current)
    {
        var size = update.Size > 0 ? $" ({Megabytes(update.Size)} MB)" : "";
        return new(AvailableTitle, "A new version is available",
            $"VideoTrimmer {update.Version} is available. You have {current}.\n\nDownload the installer{size} while you keep working. VideoTrimmer will ask before closing to install it and reopen.",
            "Later", "Download and install", Notes: update.ReleaseUrl);
    }

    /// <param name="done">0 to 1.</param>
    public static UpdateNotice Downloading(AvailableUpdate update, double done) => new(AvailableTitle, "Downloading the update",
        (update.Size > 0 ? $"{Megabytes(update.Size * done)} of {Megabytes(update.Size)} MB. " : "") + "You can keep working.", Other: "Cancel download", Progress: done);

    public static UpdateNotice DownloadFailed(AvailableUpdate update, Exception error)
    {
        var reason = error switch
        {
            HttpRequestException { StatusCode: { } code } => $"GitHub answered with an error ({(int)code}).",
            HttpRequestException or TaskCanceledException => "GitHub couldn't be reached. Check the internet connection.",
            _ => error.Message,
        };
        return new(AvailableTitle, "The update couldn't be downloaded", $"{reason}\n\nTo try again, choose Update to {update.Version} in the Help menu.");
    }

    public static UpdateNotice Ready(string version, bool hasVideo, bool exporting)
    {
        var body = $"VideoTrimmer will close, install {version} and reopen.";
        if (hasVideo) body += "\n\nThe video opens again, but segments you haven't saved in a project are not kept.";
        if (exporting) body += "\n\nWait for the export to finish first, or cancel it. VideoTrimmer will ask again then.";
        body += (hasVideo || exporting ? "\n\n" : " ") + "Windows will ask for permission.";
        return new(ReadyTitle, "The update is ready", body, "Later", exporting ? null : "Install now") { FocusDismiss = true };
    }

    public static UpdateNotice StartFailed(string setup, Exception error) =>
        new(ReadyTitle, "The update couldn't be started", $"{error.Message}\n\nTo install it, run {setup}.");

    static string Megabytes(double bytes) => $"{bytes / 1048576:N0}";
}

/// <summary>
/// The one window for everything about updates, the same in every Warm Butter app: a title with the app's icon, a large
/// heading, the words, and the buttons at the bottom right. Its result is OK only when the person agrees, Abort for the
/// quiet extra button, and Cancel for the rest. A check or download that ends while it is open changes what it says.
/// It has one size, so it opens centered instead of remembering a place.
/// </summary>
sealed class UpdateDialog : Form, ISurface
{
    readonly GlassLabel heading = new() { Font = Theme.Ui(15.75f, FontStyle.Bold), ForeColor = Theme.Text, Wrap = true };
    readonly GlassLabel body = new() { ForeColor = Theme.Secondary, Wrap = true };
    readonly GlassProgress progress = new() { AccessibleName = "Progress" };
    readonly List<GlassButton> buttons = new();
    readonly GlassToolTip tips = new();
    readonly Action<string> openLink;
    UpdateNotice notice;

    public UpdateDialog(UpdateNotice notice, Action<string> openLink)
    {
        this.notice = notice;
        this.openLink = openLink;
        using (var stream = typeof(UpdateDialog).Assembly.GetManifestResourceStream("VideoTrimmer.ico")!)
            Icon = new System.Drawing.Icon(stream);
        // The dialog border would hide the icon.
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MinimizeBox = MaximizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        AutoScaleMode = AutoScaleMode.None;
        BackColor = Theme.Dialog;
        ForeColor = Theme.Text;
        Font = Theme.Ui(9.75f);
        AccessibleRole = AccessibleRole.Dialog;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
        Controls.AddRange([heading, body, progress]);
        Fill();
    }

    public Color Surface => Theme.Dialog;

    /// <summary>The address comes from the network, so only GitHub's own pages are opened.</summary>
    static bool IsReleasePage(string? link) =>
        Uri.TryCreate(link, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps && uri.Host.Equals("github.com", StringComparison.OrdinalIgnoreCase);

    /// <summary>Changes what the open window says.</summary>
    public void Display(UpdateNotice next)
    {
        var before = notice;
        notice = next;
        if (next with { Body = before.Body, Progress = before.Progress } == before)
        {
            // Only the progress moved, so the buttons and the focus stay.
            ShowWords();
            Arrange();
            return;
        }

        Fill();
        Arrange();
        CenterToParent();
        Invalidate();
        AccessibilityObject.RaiseAutomationNotification(System.Windows.Forms.Automation.AutomationNotificationKind.Other,
            System.Windows.Forms.Automation.AutomationNotificationProcessing.MostRecent, AccessibleDescription);
    }

    void ShowWords()
    {
        Text = notice.Title;
        heading.Text = heading.AccessibleName = notice.Heading;
        body.Text = body.AccessibleName = notice.Body;
        body.Visible = notice.Body.Length > 0;
        progress.Visible = notice.Progress is not null;
        progress.Value = notice.Progress ?? -1;
        AccessibleDescription = notice.Body.Length > 0 ? notice.Heading + "\n" + notice.Body : notice.Heading;
    }

    void Fill()
    {
        ShowWords();
        var old = buttons.ToArray();
        buttons.Clear();
        if (IsReleasePage(notice.Notes))
        {
            var notes = Add("Release notes", () => OpenNotes(notice.Notes!));
            notes.AccessibleDescription = "Open the release notes in your browser";
            tips.SetToolTip(notes, notes.AccessibleDescription);
        }

        if (notice.Other is not null) Add(notice.Other, () => Finish(DialogResult.Abort));
        var dismiss = Add(notice.Dismiss, () => Finish(DialogResult.Cancel));
        var agree = notice.Action is null ? null : Add(notice.Action, () => Finish(DialogResult.OK));
        if (agree is not null) agree.Kind = ButtonKind.Primary;
        CancelButton = dismiss;
        AcceptButton = agree;
        ActiveControl = agree is null || notice.FocusDismiss ? dismiss : agree;
        foreach (var button in old) button.Dispose();
    }

    GlassButton Add(string label, Action click)
    {
        var button = new GlassButton { Text = label, AccessibleName = label };
        button.Click += (_, _) => click();
        buttons.Add(button);
        Controls.Add(button);
        return button;
    }

    void Finish(DialogResult result)
    {
        DialogResult = result;
        // Only a modal window closes by its result.
        if (!Modal) Close();
    }

    void OpenNotes(string link)
    {
        try { openLink(link); }
        catch (Exception ex) { MessageBox.Show(this, $"Could not open the release notes: {ex.Message}", "VideoTrimmer", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
    }

    int S(int logical) => LogicalToDeviceUnits(logical);

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        WindowChrome.Colors(this);
        Arrange();
    }

    protected override void OnDpiChanged(DpiChangedEventArgs e)
    {
        base.OnDpiChanged(e);
        Arrange();
    }

    void Arrange()
    {
        var frame = Size - ClientSize;
        var margin = S(24);
        // As in WB Tunes, 520 is the whole window.
        var right = S(520) - frame.Width - margin;
        var width = right - margin;
        heading.SetBounds(margin, margin, width, heading.MeasureHeight(width));
        var top = heading.Bottom + S(12);
        if (notice.Body.Length > 0)
        {
            body.SetBounds(margin, top, width, body.MeasureHeight(width));
            top = body.Bottom + (notice.Progress is null ? 0 : S(12));
        }

        if (notice.Progress is not null)
        {
            progress.SetBounds(margin, top, width, S(4));
            top = progress.Bottom;
        }

        top += S(20);
        foreach (var button in Enumerable.Reverse(buttons))
        {
            var buttonWidth = button.PreferredWidth();
            button.SetBounds(right - buttonWidth, top, buttonWidth, S(32));
            right = button.Left - S(8);
        }

        Size = new Size(S(520), top + S(32) + margin + frame.Height);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(Surface);
        FocusRing.Paint(e.Graphics, this);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) tips.Dispose();
        base.Dispose(disposing);
    }
}
