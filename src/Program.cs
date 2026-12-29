namespace VideoTrimmer;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        // Before the self-test too: it opens real windows, which should see the screen at its true scale.
        ApplicationConfiguration.Initialize();
        if (args is ["--check"])
        {
            var errors = TimeMath.SelfCheck()
                .Concat(FrameCache.SelfCheck())
                .Concat(StillCapture.SelfCheck())
                .Concat(OutputFormats.SelfCheck())
                .Concat(ExportService.SelfCheck())
                .Concat(MediaProbe.SelfCheck())
                .Concat(CutList.SelfCheck())
                .Concat(AudioWaveform.SelfCheck())
                .Concat(EditPlayer.SelfCheck())
                .Concat(TimelineControl.SelfCheck())
                .Concat(UpdateService.SelfCheck())
                .Concat(Theme.SelfCheck())
                .Concat(AppSettings.SelfCheck())
                .Concat(WindowPlaces.SelfCheck())
                .Concat(Menus.SelfCheck())
                .Concat(MainForm.TopBarSelfCheck())
                .Concat(MainForm.UpdateSelfCheck())
                .Concat(MessageBox.SelfCheck())
                .Concat(PreferencesDialog.SelfCheck())
                .Concat(Toast.SelfCheck())
                .Concat(DropPrompt.SelfCheck())
                .Concat(SidePanel.SelfCheck())
                .Concat(FfmpegRunner.SelfCheck())
                .ToList();
            var path = Path.Combine(Path.GetTempPath(), "vt-check.txt");
            File.WriteAllLines(path, errors.Count == 0 ? ["ok"] : errors);
            Environment.Exit(errors.Count == 0 ? 0 : 1);
        }

        if (args is ["--find-ffmpeg"])
        {
            // Build scripts use this to confirm which FFmpeg a packaged copy picks up.
            var runner = new FfmpegRunner();
            File.WriteAllLines(Path.Combine(Path.GetTempPath(), "vt-ffmpeg.txt"), [runner.Ffmpeg ?? "", runner.Ffprobe ?? ""]);
            Environment.Exit(runner.Ffmpeg is null || runner.Ffprobe is null ? 1 : 0);
        }

        if (args is ["--render", var folder])
            Environment.Exit(MainForm.Render(Path.GetFullPath(folder)));
        if (args is ["--render-project", var project, var projectFolder])
            Environment.Exit(MainForm.Render(Path.GetFullPath(projectFolder), Path.GetFullPath(project)));

        var startup = args.Length > 0 && File.Exists(args[0]) ? args[0] : null;
        var settings = AppSettings.Load();
        Theme.Apply(settings.DarkTheme, settings.Accent);
        Application.Run(new MainForm(startup, settings: settings, places: new WindowPlaces(WindowPlaces.DefaultPath)));
    }
}
