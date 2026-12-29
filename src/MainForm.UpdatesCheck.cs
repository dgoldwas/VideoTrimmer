using System.Net;

namespace VideoTrimmer;

// The self-check of the update window: every way a check, download or install can go, with a source that stays on this PC.
public sealed partial class MainForm
{
    const string CheckedVersion = "2026.12.28.2";
    const string NewVersion = "2026.12.29.1";
    const string NotesLink = "https://github.com/dgoldwas/VideoTrimmer/releases/tag/v" + NewVersion;
    static readonly AvailableUpdate NewRelease = new(NewVersion, "", NotesLink, "x-Setup.exe", "", 52 * 1048576, null);
    static readonly ReleaseCheck NothingNewer = new(null, NotesLink);

    [System.Runtime.InteropServices.DllImport("user32.dll", EntryPoint = "PostMessageW")]
    static extern bool PostMessage(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam);

    internal static IReadOnlyList<string> UpdateSelfCheck()
    {
        var errors = new List<string>();
        // One message loop for every window, since closing the window a loop was started for ends the loop.
        using var loop = new ApplicationContext();
        using var start = new System.Windows.Forms.Timer { Interval = 1 };
        start.Tick += async (_, _) =>
        {
            start.Stop();
            try { await CheckUpdatesAsync((condition, message) => { if (!condition) errors.Add("updates: " + message); }); }
            catch (Exception ex) { errors.Add("updates: " + ex); }
            loop.ExitThread();
        };
        start.Start();
        Application.Run(loop);
        return errors;
    }

    static async Task CheckUpdatesAsync(Action<bool, string> expect)
    {
        async Task Run(Func<MainForm, Task> steps)
        {
            using var form = new MainForm(null, checkForUpdates: false) { Opacity = 0, ShowInTaskbar = false };
            form.Show();
            // A window nobody closes must fail the check, not hold it up.
            var running = steps(form);
            if (await Task.WhenAny(running, Task.Delay(20000)) != running)
                expect(false, "left open: " + string.Join(", ", form.OpenWindows().Select(Describe)));
            else await running;
            form.exporting = false;
            foreach (var window in form.OpenWindows()) window.Close();
            await Task.Delay(50);
            if (!form.IsDisposed) form.Close();
        }

        await Run(async form =>
        {
            foreach (var part in new[] { form.CheckAutomaticAsync, form.CheckResultsAsync, form.CheckMinimizedAsync, form.CheckDownloadAsync, (Func<Action<bool, string>, Task>)form.CheckDuringExportAsync })
            {
                form.availableUpdate = null;
                form.pendingUpdateSetup = null;
                foreach (var (toast, _) in form.toasts.ToList()) form.RemoveToast(toast);
                await part(expect);
                await form.NoWindowAsync();
            }
        });

        var installed = new List<string>();
        void Install(string setup, string version, string? video) => installed.Add($"{setup}|{version}|{video}");
        await Run(async form =>
        {
            form.updateSource = Source(() => new ReleaseCheck(NewRelease, NotesLink), install: Install);
            form.ClickUpdate();
            Press(await form.WindowAsync(), "Download and install");
            Press(await form.WindowAsync("Update ready"), "Later");
            expect(await form.NoWindowAsync() && !form.IsDisposed, "Later keeps the window open");
            // As when unsaved segments are kept after all.
            void Stay(object? sender, FormClosingEventArgs e) => e.Cancel = true;
            form.FormClosing += Stay;
            form.ClickUpdate();
            Press(await form.WindowAsync(), "Install now");
            await Task.Delay(100);
            form.FormClosing -= Stay;
            expect(!form.IsDisposed, "the window can stay open after Install now");
        });
        expect(installed.Count == 0, "closing the window later must not install what was put off");

        await Run(async form =>
        {
            form.updateSource = Source(() => new ReleaseCheck(NewRelease, NotesLink), install: Install);
            form.ClickUpdate();
            Press(await form.WindowAsync(), "Download and install");
            var ready = await form.WindowAsync("Update ready");
            form.input = @"C:\Videos\holiday.mp4";
            Press(ready, "Install now");
            await Task.Delay(100);
            expect(form.IsDisposed, "Install now closes the window");
        });
        expect(installed.SequenceEqual([$@"setup.exe|{NewVersion}|C:\Videos\holiday.mp4"]), $"Install now installed {string.Join(", ", installed)}");

        await Run(async form =>
        {
            form.updateSource = Source(() => new ReleaseCheck(NewRelease, NotesLink), install: (_, _, _) => throw new InvalidOperationException("PowerShell is blocked."));
            form.ClickUpdate();
            Press(await form.WindowAsync(), "Download and install");
            Press(await form.WindowAsync("Update ready"), "Install now");
            // The main window has closed by then, so this one stands alone.
            await Task.Delay(150);
            var alone = await form.WindowAsync("Update ready");
            expect(Describe(alone) == "Update ready / The update couldn't be started / PowerShell is blocked.\n\nTo install it, run setup.exe. / Close" && alone!.ShowInTaskbar, $"an installer that can't start shows \"{Describe(alone)}\"");
            Press(alone, "Close");
            expect(await form.NoWindowAsync(), "that window closes too");
        });
    }

    static UpdateSource Source(Func<ReleaseCheck> check, Func<IProgress<double>?, Task<string>>? download = null, Action<string, string, string?>? install = null, List<string>? opened = null) => new()
    {
        CurrentVersion = CheckedVersion,
        Check = async _ =>
        {
            await Task.Yield();
            return check();
        },
        Download = (_, progress, cancellation) =>
        {
            progress?.Report(0.42);
            return (download?.Invoke(progress) ?? Task.FromResult("setup.exe")).WaitAsync(cancellation);
        },
        Install = install ?? ((_, _, _) => throw new InvalidOperationException("Nothing was to be installed.")),
        OpenLink = link => opened?.Add(link),
    };

    /// <summary>Chooses the Help menu's update item without waiting for the window it opens to close.</summary>
    void ClickUpdate() => BeginInvoke(OnUpdateClick);

    Form[] OpenWindows() => Application.OpenForms.Cast<Form>().Where(window => window != this && window.Visible).ToArray();

    /// <summary>The window over this one once it is there, or null when none opens.</summary>
    async Task<Form?> WindowAsync(string? title = null)
    {
        for (var i = 0; i < 100; i++)
        {
            if (OpenWindows().LastOrDefault(window => title is null || window.Text == title) is { } window)
            {
                await Task.Delay(30);
                return window;
            }

            await Task.Delay(15);
        }

        return null;
    }

    async Task<bool> NoWindowAsync()
    {
        await Task.Delay(150);
        return OpenWindows().Length == 0;
    }

    static void Press(Form? window, string label) => window?.Controls.OfType<GlassButton>().FirstOrDefault(button => button.Text == label)?.PerformClick();

    static void PressKey(Form? window, Keys key)
    {
        if (window is not null) PostMessage((window.ActiveControl ?? window).Handle, 0x0100, (IntPtr)(int)key, (IntPtr)1); // WM_KEYDOWN
    }

    static IEnumerable<Control> Parts(Form window) => window.Controls.Cast<Control>().Where(control => control.Visible);

    static string Describe(Form? window) => window is null ? "no window"
        : string.Join(" / ", new[] { window.Text }
            .Concat(window.Controls.OfType<GlassLabel>().Where(label => label.Visible).OrderBy(label => label.Top).Select(label => label.Text))
            .Concat(window.Controls.OfType<GlassProgress>().Where(bar => bar.Visible).Select(bar => bar.Value < 0 ? "(progress)" : $"({bar.Value:P0})"))
            .Append(string.Join(", ", window.Controls.OfType<GlassButton>().OrderBy(button => button.Left).Select(button => button.Text + (button.Kind == ButtonKind.Primary ? "*" : "")))));

    /// <summary>What a check by the person must never use for its answer.</summary>
    bool AnswersElsewhere => toasts.Count > 0 || workStatus.Message.Text.Contains("up to date") || workStatus.Message.Text.Contains("update", StringComparison.OrdinalIgnoreCase);

    async Task CheckAutomaticAsync(Action<bool, string> expect)
    {
        updateSource = Source(() => NothingNewer);
        await CheckForUpdateAsync(manual: false);
        expect(await NoWindowAsync() && !AnswersElsewhere, "an automatic check says nothing when up to date");
        updateSource = Source(() => throw new HttpRequestException("offline"));
        await CheckForUpdateAsync(manual: false);
        expect(await NoWindowAsync() && !AnswersElsewhere, "an automatic check says nothing when offline");
        updateSource = Source(() => new ReleaseCheck(NewRelease, NotesLink));
        await CheckForUpdateAsync(manual: false);
        await CheckForUpdateAsync(manual: false);
        expect(await NoWindowAsync() && toasts.Count == 1 && topBar.HelpDot, "an automatic check announces a release once, without a window");
        expect(HelpItems().Any(item => item.Text == "Update to " + NewVersion), "the Help menu offers the release");

        // Asking while the automatic check is still running gets that check's answer.
        foreach (var (toast, _) in toasts.ToList()) RemoveToast(toast);
        availableUpdate = null;
        var checks = 0;
        var answer = new TaskCompletionSource<ReleaseCheck>();
        updateSource = new UpdateSource { CurrentVersion = CheckedVersion, Check = _ => { checks++; return answer.Task; } };
        var running = CheckForUpdateAsync(manual: false);
        expect(HelpItems().First(item => item.Text!.StartsWith("Check")).Enabled, "a check can be asked for during an automatic one");
        OnUpdateClick();
        expect(!HelpItems().First(item => item.Text!.StartsWith("Check")).Enabled, "the menu item waits for the check the person started");
        expect(await NoWindowAsync(), "a quick check opens nothing before its answer");
        var window = await WindowAsync();
        expect(Describe(window) == "Check for Updates / Checking for updates… / (progress) / Cancel" && !AnswersElsewhere, $"a slow check shows \"{Describe(window)}\"");
        OnUpdateClick();
        answer.SetResult(NothingNewer);
        await Task.Delay(100);
        expect(window?.Visible == true && Describe(window).Contains("VideoTrimmer is up to date") && OpenWindows().Length == 1 && checks == 1, "the same window shows the slow check's answer");
        expect(window is not null && Math.Abs(window.Top + window.Height / 2 - (Top + Height / 2)) <= 2, "the window stays centered when it changes");
        PressKey(window, Keys.Escape);
        await running;
        expect(await NoWindowAsync(), "the answer closes");

        // Cancel, Esc and the close button stop a slow check; a late answer stays away and the next check works.
        foreach (var close in new Action<Form?>[] { form => Press(form, "Cancel"), form => PressKey(form, Keys.Escape), form => form?.Close() })
        {
            var late = new TaskCompletionSource<ReleaseCheck>();
            var canceled = false;
            updateSource = new UpdateSource { CurrentVersion = CheckedVersion, Check = token => { token.Register(() => canceled = true); return late.Task; } };
            ClickUpdate();
            close(await WindowAsync());
            await Task.Delay(60);
            expect(canceled && HelpItems().First(item => item.Text!.StartsWith("Check")).Enabled, "Cancel stops the check");
            late.SetResult(new ReleaseCheck(NewRelease, NotesLink));
            expect(await NoWindowAsync() && !AnswersElsewhere && availableUpdate is null, "a canceled check says nothing");
        }

        updateSource = Source(() => NothingNewer);
        ClickUpdate();
        window = await WindowAsync();
        expect(Describe(window).Contains("is up to date"), "a check works after a canceled one");
        window?.Close();
    }

    async Task CheckResultsAsync(Action<bool, string> expect)
    {
        var opened = new List<string>();
        var checks = 0;
        async Task Is(string state, Func<ReleaseCheck> check, string wanted, Action<Form?> close)
        {
            availableUpdate = null;
            updateSource = Source(() => { checks++; return check(); }, _ => throw new InvalidOperationException("Downloaded without being asked."), opened: opened);
            ClickUpdate();
            var window = await WindowAsync();
            expect(Describe(window) == wanted, $"{state} shows \"{Describe(window).ReplaceLineEndings(" ")}\"");
            expect(!AnswersElsewhere, $"{state} also shows outside its window");
            if (window is null) return;
            expect(window.Modal && window.Owner == this && !window.ShowInTaskbar && !window.MinimizeBox && !window.MaximizeBox && window.ControlBox && window.FormBorderStyle != FormBorderStyle.None,
                $"{state} is a window of its own over this one");
            expect(Math.Abs(window.Left + window.Width / 2 - (Left + Width / 2)) <= 2 && Math.Abs(window.Top + window.Height / 2 - (Top + Height / 2)) <= 2, $"{state} is centered on the main window");
            expect(Parts(window).All(control => window.ClientRectangle.Contains(control.Bounds) && !Parts(window).Any(other => other != control && other.Bounds.IntersectsWith(control.Bounds))),
                $"{state} has room for everything");
            expect(Parts(window).OfType<GlassLabel>().All(label => label.Height >= label.MeasureHeight(label.Width)), $"{state} shows all of its text");
            expect(window.AccessibleDescription?.Contains(Parts(window).OfType<GlassLabel>().Last().Text) == true, $"{state} is read out");

            // A second check brings this window forward instead of asking again.
            var asked = checks;
            ClickUpdate();
            await Task.Delay(60);
            expect(OpenWindows().SequenceEqual([window]) && checks == asked, $"a second check during {state} keeps the one window");
            close(window);
            expect(await NoWindowAsync(), $"{state} closes");
            expect(!AnswersElsewhere && !IsDisposed, $"{state} leaves nothing behind");
        }

        const string upToDate = "Check for Updates / VideoTrimmer is up to date / You have VideoTrimmer " + CheckedVersion + ". / Release notes, Close";
        await Is("up to date", () => NothingNewer, upToDate, window => Press(window, "Close"));
        await Is("up to date", () => NothingNewer, upToDate, window => PressKey(window, Keys.Escape));
        await Is("up to date", () => NothingNewer, upToDate, window => PressKey(window, Keys.Enter));
        await Is("up to date without a page", () => new ReleaseCheck(null, "file:///C:/x.exe"), upToDate.Replace("Release notes, ", ""), window => window?.Close());

        const string available = "Update available / A new version is available / VideoTrimmer " + NewVersion + " is available. You have " + CheckedVersion
            + ".\n\nDownload the installer (52 MB) while you keep working. VideoTrimmer will ask before closing to install it and reopen. / Release notes, Later, Download and install*";
        var found = new ReleaseCheck(NewRelease, NotesLink);
        await Is("available", () => found, available, window => Press(window, "Later"));
        await Is("available", () => found, available, window => PressKey(window, Keys.Escape));
        await Is("available", () => found, available, window => PostMessage(window!.Handle, 0x0112, (IntPtr)0xF060, IntPtr.Zero)); // The title's close button.
        await Is("available without a size", () => found with { Update = NewRelease with { Size = 0 } }, available.Replace(" (52 MB)", ""), window =>
        {
            Press(window, "Release notes");
            expect(opened.SequenceEqual([NotesLink]) && window?.Visible == true, "Release notes opens the page and keeps the window");
            Press(window, "Later");
        });

        foreach (var (error, text) in new (Exception, string)[]
        {
            (new HttpRequestException("No such host is known."), "GitHub couldn't be reached. Check the internet connection and try again."),
            (new TaskCanceledException("It took too long."), "GitHub couldn't be reached. Check the internet connection and try again."),
            (new HttpRequestException("403", null, HttpStatusCode.Forbidden), "GitHub is limiting how often this computer can ask. Try again in an hour, or see the releases at https://github.com/dgoldwas/VideoTrimmer/releases."),
            (new HttpRequestException("404", null, HttpStatusCode.NotFound), "GitHub didn't find a VideoTrimmer release. See https://github.com/dgoldwas/VideoTrimmer/releases."),
            (new HttpRequestException("502", null, HttpStatusCode.BadGateway), "GitHub answered with an error (502). Try again later, or see the releases at https://github.com/dgoldwas/VideoTrimmer/releases."),
            (new InvalidDataException("Release 2026.12.29.1 has no installer."), "Release 2026.12.29.1 has no installer. Try again later, or see the releases at https://github.com/dgoldwas/VideoTrimmer/releases."),
            (new System.Text.Json.JsonException("'<' is an invalid start"), "GitHub's answer couldn't be read. Try again later, or see the releases at https://github.com/dgoldwas/VideoTrimmer/releases."),
        })
            await Is("failed", () => throw error, $"Check for Updates / VideoTrimmer couldn't check for updates / {text} / Close", window => PressKey(window, Keys.Escape));
    }

    async Task CheckMinimizedAsync(Action<bool, string> expect)
    {
        updateSource = Source(() => NothingNewer);
        WindowState = FormWindowState.Minimized;
        ClickUpdate();
        expect(await NoWindowAsync(), "an answer waits while the window is minimized");
        WindowState = FormWindowState.Normal;
        var window = await WindowAsync();
        expect(Describe(window).Contains("is up to date"), "the answer shows once the window is back");
        window?.Close();
        await NoWindowAsync();
    }

    async Task CheckDownloadAsync(Action<bool, string> expect)
    {
        var downloads = 0;
        var download = new TaskCompletionSource<string>();
        IProgress<double>? arriving = null;
        updateSource = Source(() => new ReleaseCheck(NewRelease, NotesLink), progress => { downloads++; arriving = progress; return download.Task; });
        ClickUpdate();
        PressKey(await WindowAsync(), Keys.Enter);
        expect(await NoWindowAsync() && downloads == 1, "Enter downloads the update without keeping a window open");
        expect(HelpItems().Any(item => item.Text!.StartsWith("Downloading… 42") && item.Enabled) && workStatus.Message.Text.StartsWith("Downloading the update… 42"), "the Help menu and the status line show the download's progress");

        const string downloading = "Update available / Downloading the update / 22 of 52 MB. You can keep working. / (42%) / Cancel download, Close";
        ClickUpdate();
        var window = await WindowAsync();
        expect(Describe(window) == downloading, $"asking during the download shows \"{Describe(window)}\"");
        var focused = window?.ActiveControl;
        arriving?.Report(0.5);
        await Task.Delay(60);
        expect(Describe(window) == downloading.Replace("22 of", "26 of").Replace("42%", "50%") && focused is not null && window?.ActiveControl == focused, "the window follows the download");
        PressKey(window, Keys.Escape);
        expect(await NoWindowAsync() && updateDownload is not null, "Esc closes the window and the download goes on");

        ClickUpdate();
        Press(await WindowAsync(), "Cancel download");
        expect(await NoWindowAsync() && updateDownload is null && !AnswersElsewhere, "Cancel download stops it and leaves nothing behind");
        expect(HelpItems().Any(item => item.Text == "Update to " + NewVersion && item.Enabled), "a canceled download can be started again");

        // The download ends while its window is still open; the same window goes on to the question.
        ClickUpdate();
        Press(await WindowAsync(), "Download and install");
        await Task.Delay(60);
        ClickUpdate();
        window = await WindowAsync();
        download.SetResult("setup.exe");
        await Task.Delay(100);
        const string ready = "Update ready / The update is ready / VideoTrimmer will close, install " + NewVersion + " and reopen. Windows will ask for permission. / Later, Install now*";
        expect(downloads == 2 && window?.Visible == true && Describe(window) == ready && OpenWindows().Length == 1, $"a finished download shows \"{Describe(window)}\"");
        expect(!AnswersElsewhere, "a finished download clears the status line");
        // The question can appear while the person is typing, so Enter or Space alone must not close the app.
        expect((window?.ActiveControl as GlassButton)?.Text == "Later", "the keyboard starts on Later when the question opens by itself");
        PressKey(window, Keys.Enter);
        expect(await NoWindowAsync() && !IsDisposed, "Enter puts installing off");
        expect(HelpItems().Any(item => item.Text == "Install update") && topBar.HelpDot, "the Help menu offers to install later");
        input = @"C:\Videos\holiday.mp4";
        ClickUpdate();
        window = await WindowAsync();
        expect(downloads == 2 && Describe(window) == ready.Replace(" Windows", "\n\nThe video opens again, but segments you haven't saved in a project are not kept.\n\nWindows"), $"installing later shows \"{Describe(window)}\"");
        PressKey(window, Keys.Escape);
        expect(await NoWindowAsync() && !IsDisposed, "Esc puts installing off");
        input = null;

        foreach (var (error, reason) in new (Exception, string)[]
        {
            (new IOException("The disk is full."), "The disk is full."),
            (new HttpRequestException("reset"), "GitHub couldn't be reached. Check the internet connection."),
            (new HttpRequestException("503", null, HttpStatusCode.ServiceUnavailable), "GitHub answered with an error (503)."),
        })
        {
            pendingUpdateSetup = null;
            updateSource = Source(() => new ReleaseCheck(NewRelease, NotesLink), _ => Task.FromException<string>(error));
            ClickUpdate();
            Press(await WindowAsync("Update available"), "Download and install");
            await Task.Delay(60);
            window = await WindowAsync();
            expect(Describe(window) == $"Update available / The update couldn't be downloaded / {reason}\n\nTo try again, choose Update to {NewVersion} in the Help menu. / Close" && !AnswersElsewhere, $"a failed download shows \"{Describe(window)}\"");
            window?.Close();
            await NoWindowAsync();
            expect(HelpItems().Any(item => item.Text == "Update to " + NewVersion && item.Enabled), "a failed download can be tried again");
        }
    }

    async Task CheckDuringExportAsync(Action<bool, string> expect)
    {
        updateSource = Source(() => new ReleaseCheck(NewRelease, NotesLink));
        exporting = true;
        SetStatus("Encoding exact frames…", StatusKind.Busy);
        ClickUpdate();
        Press(await WindowAsync("Update available"), "Download and install");
        expect(await NoWindowAsync() && toasts.Count == 0, "a download that ends during an export waits");
        expect(workStatus.Message.Text == "Encoding exact frames…", "an update leaves the export's status alone");
        ClickUpdate();
        var window = await WindowAsync();
        expect(Describe(window) == "Update ready / The update is ready / VideoTrimmer will close, install " + NewVersion
            + " and reopen.\n\nWait for the export to finish first, or cancel it. VideoTrimmer will ask again then.\n\nWindows will ask for permission. / Later", $"installing during an export shows \"{Describe(window)}\"");
        Press(window, "Later");
        await NoWindowAsync();
        exporting = false;
        window = await WindowAsync("Update ready");
        expect(Describe(window).EndsWith("Later, Install now*"), "the export's end brings the question");
        window?.Close();
        await Task.Delay(400);
        expect(OpenWindows().Length == 0, "the question is asked once");
    }
}
