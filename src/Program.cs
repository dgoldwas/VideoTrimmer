namespace VideoTrimmer;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        // The self-test and the pictures open real windows, so they run on a desktop nobody sees. A normal start doesn't come here.
        if (args is ["--check" or "--render" or "--render-project", ..] && HiddenDesktop.Rerun() is { } code) Environment.Exit(code);

        // Before the self-test too: it opens real windows, which should see the screen at its true scale.
        ApplicationConfiguration.Initialize();
        if (args is ["--check", .. var parts])
        {
            // Names after --check run only those parts, which can then run side by side with a TEMP of their own.
            (string Name, Func<IReadOnlyList<string>> Run)[] all =
            [
                ("TimeMath", TimeMath.SelfCheck),
                ("FrameCache", FrameCache.SelfCheck),
                ("StillCapture", StillCapture.SelfCheck),
                ("OutputFormats", OutputFormats.SelfCheck),
                ("ExportService", ExportService.SelfCheck),
                ("MediaProbe", MediaProbe.SelfCheck),
                ("CutList", CutList.SelfCheck),
                ("AudioWaveform", AudioWaveform.SelfCheck),
                ("EditPlayer", EditPlayer.SelfCheck),
                ("TimelineControl", TimelineControl.SelfCheck),
                ("UpdateService", UpdateService.SelfCheck),
                ("Theme", Theme.SelfCheck),
                ("AppSettings", AppSettings.SelfCheck),
                ("BusySettings", MainForm.BusySettingsSelfCheck),
                ("WindowPlaces", WindowPlaces.SelfCheck),
                ("Menus", Menus.SelfCheck),
                ("TopBar", MainForm.TopBarSelfCheck),
                ("Update", MainForm.UpdateSelfCheck),
                ("MessageBox", MessageBox.SelfCheck),
                ("PreferencesDialog", PreferencesDialog.SelfCheck),
                ("Toast", Toast.SelfCheck),
                ("DropPrompt", DropPrompt.SelfCheck),
                ("SidePanel", SidePanel.SelfCheck),
                ("FfmpegRunner", FfmpegRunner.SelfCheck),
                ("HelpPage", HelpPage.SelfCheck),
                ("Help", MainForm.HelpSelfCheck),
            ];
            var errors = parts.Except(all.Select(part => part.Name)).Select(name => "There is no check named " + name).ToList();
            foreach (var (name, run) in all)
                if (parts.Length == 0 || parts.Contains(name)) errors.AddRange(run());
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
