namespace VideoTrimmer;

// The Help menu offers a manual check; its item changes to "Update to …", and Help gets a dot, when a release is available.
// Whatever the person asks for is answered in the update window (UpdateDialog), one at a time.
public sealed partial class MainForm
{
    readonly System.Windows.Forms.Timer updateTimer = new() { Interval = (int)TimeSpan.FromHours(6).TotalMilliseconds };
    readonly CancellationTokenSource updateLifetime = new();
    UpdateSource updateSource = new();
    AvailableUpdate? availableUpdate;
    UpdateDialog? updateDialog;
    /// <summary>What the open update window's main, extra and closing buttons do, once it has closed.</summary>
    (Action? Agree, Action? Other, Action? Dismiss) updateAnswers;
    /// <summary>The check that is running, or null.</summary>
    CancellationTokenSource? updateCheck;
    /// <summary>The person is waiting for the check that is running.</summary>
    bool updateCheckAsked;
    /// <summary>The download that is running, or null, and how much of the installer is here.</summary>
    CancellationTokenSource? updateDownload;
    double updateDownloaded;
    string? pendingUpdateSetup;
    string? pendingUpdateVersion;
    /// <summary>The question whether to install is waiting for an export to finish.</summary>
    bool installQuestionWaits;
    /// <summary>The person agreed to install, so closing the window hands over the installer.</summary>
    bool installPendingUpdate;
    /// <summary>What the status strip was last told about the download.</summary>
    string? updateStatus;

    string UpdateLabel => updateDownload is not null ? $"Downloading… {updateDownloaded:P0}"
        : pendingUpdateSetup is not null ? "Install update"
        : availableUpdate is { } found ? $"Update to {found.Version}"
        : "Check for updates";

    void StartUpdateChecks()
    {
        if (UpdateService.TakeLastResult() is { } result)
        {
            if (result.StartsWith("failed", StringComparison.OrdinalIgnoreCase))
                SetStatus($"The last update didn't install ({result["failed: ".Length..]}). Check for updates to try again.", StatusKind.Error);
            else if (result.StartsWith("installed", StringComparison.OrdinalIgnoreCase))
                SetStatus($"Updated to VideoTrimmer {UpdateService.CurrentVersion}.", StatusKind.Good);
        }

        updateTimer.Tick += async (_, _) => await CheckForUpdateAsync(manual: false);
        updateTimer.Start();
        // Let the window open first; the check is a single small request.
        _ = Task.Delay(TimeSpan.FromSeconds(5), updateLifetime.Token).ContinueWith(_ =>
        {
            if (!IsDisposed && IsHandleCreated) BeginInvoke(async () => await CheckForUpdateAsync(manual: false));
        }, TaskContinuationOptions.OnlyOnRanToCompletion);
    }

    void StopUpdateChecks()
    {
        updateTimer.Stop();
        try { updateLifetime.Cancel(); } catch (ObjectDisposedException) { }
    }

    void ShowAbout()
    {
        MessageBox.Show(this,
            $"VideoTrimmer {UpdateService.CurrentVersion}\n\nCuts a video down to the parts you want to keep.\nUses FFmpeg for reading and writing video, and NAudio for playback sound.",
            "About VideoTrimmer", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    /// <summary>The download's progress for the status strip, unless an export or the filmstrip is using it; null ends it.</summary>
    void ShowUpdateStatus(string? text)
    {
        if (IsDisposed || exporting || filmstrip.Building is not null) return;
        if (text is not null) WriteStrip(text, StatusKind.Busy);
        else if (updateStatus is not null && workStatus.Message.Text == updateStatus) ShowIdle();
        updateStatus = text;
    }

    /// <summary>
    /// Shows <paramref name="notice"/> in the update window and runs the answer's action once it closes. A window that is
    /// already open changes to the new notice and its answers, and this returns at once.
    /// </summary>
    void ShowUpdateWindow(UpdateNotice notice, Action? agree = null, Action? other = null, Action? dismiss = null)
    {
        updateAnswers = (agree, other, dismiss);
        if (updateDialog is { } open)
        {
            open.Display(notice);
            return;
        }

        DialogResult result;
        using (updateDialog = new UpdateDialog(notice, updateSource.OpenLink) { Opacity = Opacity })
        {
            try { result = updateDialog.ShowDialog(this); }
            finally { updateDialog = null; }
        }

        if (IsDisposed) return;
        (result switch
        {
            DialogResult.OK => updateAnswers.Agree,
            DialogResult.Abort => updateAnswers.Other,
            _ => updateAnswers.Dismiss,
        })?.Invoke();
    }

    /// <summary>A result can come after the window was minimized; it waits until there is a window to show it over.</summary>
    async Task UntilRestoredAsync()
    {
        while (WindowState == FormWindowState.Minimized) await Task.Delay(250, updateLifetime.Token);
    }

    /// <param name="manual">The person asked, so the answer is shown. Otherwise only a new release is news.</param>
    async Task CheckForUpdateAsync(bool manual)
    {
        if (updateDownload is not null || pendingUpdateSetup is not null || IsDisposed) return;
        if (manual && !updateCheckAsked)
        {
            updateCheckAsked = true;
            ShowCheckingSoon();
        }

        // The check that is running answers this one too.
        if (updateCheck is not null) return;
        using var check = CancellationTokenSource.CreateLinkedTokenSource(updateLifetime.Token);
        updateCheck = check;
        try
        {
            UpdateNotice answer;
            try
            {
                var found = await updateSource.Check(check.Token);
                if (check.IsCancellationRequested || IsDisposed) return;
                var known = availableUpdate?.Version;
                availableUpdate = found.Update;
                topBar.HelpDot = availableUpdate is not null;
                answer = availableUpdate is { } update ? UpdateNotice.Available(update, updateSource.CurrentVersion) : UpdateNotice.UpToDate(updateSource.CurrentVersion, found.LatestUrl);
                // A release found in the background is only announced once, and never over an export or playback.
                if (!updateCheckAsked && availableUpdate is { } news && news.Version != known && !exporting && !player.IsPlaying)
                    ShowToast($"VideoTrimmer {news.Version} is available. Open the Help menu to update.");
            }
            catch (Exception ex) when (!check.IsCancellationRequested)
            {
                // Offline or GitHub unavailable: automatic checks try again later.
                answer = UpdateNotice.CheckFailed(ex);
            }

            updateCheck = null;
            if (!updateCheckAsked) return;
            await UntilRestoredAsync();
            updateCheckAsked = false;
            ShowUpdateWindow(answer, agree: DownloadUpdate);
        }
        catch (OperationCanceledException) when (check.IsCancellationRequested) { }
        finally
        {
            if (updateCheck == check) updateCheck = null;
        }
    }

    /// <summary>Most checks answer at once; a slow one says that it is running and can be canceled.</summary>
    async void ShowCheckingSoon()
    {
        await Task.Delay(500);
        if (updateCheckAsked && updateCheck is { } check && !IsDisposed && updateDialog is null && WindowState != FormWindowState.Minimized)
            ShowUpdateWindow(UpdateNotice.Checking(), dismiss: () =>
            {
                updateCheckAsked = false;
                if (updateCheck != check) return;
                updateCheck = null;
                check.Cancel();
            });
    }

    async void OnUpdateClick()
    {
        if (updateDialog is { } open) open.Activate();
        else if (updateDownload is { } download && availableUpdate is { } coming)
            ShowUpdateWindow(UpdateNotice.Downloading(coming, updateDownloaded), other: () =>
            {
                if (updateDownload == download) download.Cancel();
            });
        else if (pendingUpdateSetup is not null) AskToInstall();
        else if (availableUpdate is { } update) ShowUpdateWindow(UpdateNotice.Available(update, updateSource.CurrentVersion), agree: DownloadUpdate);
        else await CheckForUpdateAsync(manual: true);
    }

    async void DownloadUpdate()
    {
        if (availableUpdate is not { } update || updateDownload is not null || pendingUpdateSetup is not null) return;
        using var download = CancellationTokenSource.CreateLinkedTokenSource(updateLifetime.Token);
        updateDownload = download;
        updateDownloaded = 0;
        try
        {
            Exception? failure = null;
            try
            {
                var progress = new Progress<double>(done =>
                {
                    // The last report can arrive after the download has ended.
                    if (updateDownload != download || IsDisposed) return;
                    // The installer comes in small pieces; only a whole percent is worth showing.
                    if ((int)(done * 100) == (int)(updateDownloaded * 100)) return;
                    updateDownloaded = done;
                    ShowUpdateStatus($"Downloading the update… {done:P0}");
                    updateDialog?.Display(UpdateNotice.Downloading(update, done));
                });
                pendingUpdateSetup = await updateSource.Download(update, progress, download.Token);
                pendingUpdateVersion = update.Version;
            }
            catch (Exception ex) when (!download.IsCancellationRequested) { failure = ex; }

            updateDownload = null;
            ShowUpdateStatus(null);
            await UntilRestoredAsync();
            if (failure is not null) ShowUpdateWindow(UpdateNotice.DownloadFailed(update, failure));
            // An export goes on undisturbed, unless the person is looking at the download.
            else if (exporting && updateDialog is null) AskToInstallAfterExport();
            else AskToInstall();
        }
        catch (OperationCanceledException) when (download.IsCancellationRequested)
        {
            updateDownload = null;
            ShowUpdateStatus(null);
        }
    }

    void AskToInstall()
    {
        if (exporting) AskToInstallAfterExport();
        ShowUpdateWindow(UpdateNotice.Ready(pendingUpdateVersion ?? "", input is not null, exporting), agree: () =>
        {
            // OnFormClosed hands the installer to the helper once the window is gone. If the window stays open after all,
            // to keep unsaved segments, closing it later installs nothing.
            installPendingUpdate = true;
            Close();
            installPendingUpdate = false;
        });
    }

    async void AskToInstallAfterExport()
    {
        if (installQuestionWaits) return;
        installQuestionWaits = true;
        try
        {
            while (exporting) await Task.Delay(250, updateLifetime.Token);
            await UntilRestoredAsync();
        }
        catch (OperationCanceledException) { return; }
        finally { installQuestionWaits = false; }
        AskToInstall();
    }

    /// <summary>Called as the window closes: hands a downloaded update to the installer helper.</summary>
    void LaunchPendingUpdate()
    {
        if (!installPendingUpdate || pendingUpdateSetup is null) return;
        try
        {
            updateSource.Install(pendingUpdateSetup, pendingUpdateVersion ?? "", input);
        }
        catch (Exception ex)
        {
            // The main window is gone, so this one stands alone.
            using var dialog = new UpdateDialog(UpdateNotice.StartFailed(pendingUpdateSetup, ex), updateSource.OpenLink)
            {
                StartPosition = FormStartPosition.CenterScreen, ShowInTaskbar = true, Opacity = Opacity,
            };
            dialog.ShowDialog();
        }
    }
}
