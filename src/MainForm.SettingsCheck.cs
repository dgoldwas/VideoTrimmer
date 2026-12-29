namespace VideoTrimmer;

// The self-check of a settings file that another program holds as VideoTrimmer starts, in the real main window and Preferences.
public sealed partial class MainForm
{
    internal static IReadOnlyList<string> BusySettingsSelfCheck()
    {
        var errors = new List<string>();
        void Expect(bool condition, string message)
        {
            if (!condition) errors.Add("busy settings: " + message);
        }

        var (startDark, startAccent) = (Theme.IsDark, Theme.CurrentTint.Name);
        var folder = Path.Combine(Path.GetTempPath(), "vt-busy-check-" + Guid.NewGuid().ToString("N"));
        var path = Path.Combine(folder, "settings.json");
        try
        {
            new AppSettings { DarkTheme = false, Accent = "Sky" }.Save(path);
            var before = File.ReadAllText(path);
            FileStream Hold() => File.Open(path, FileMode.Open, FileAccess.Read, FileShare.None);

            AppSettings settings;
            using (Hold()) settings = AppSettings.Load(path);
            Theme.Apply(settings.DarkTheme, settings.Accent);
            using var form = new MainForm(null, checkForUpdates: false, settings: settings) { Opacity = 0, ShowInTaskbar = false };
            form.Show();
            Application.DoEvents();
            int Warnings() => form.toasts.Count(shown => shown.Toast.AccessibleName == SettingsUnreadable);
            Expect(Warnings() == 1 && form.toasts.Count == 1, "one warning says that the preferences couldn't be read");

            // Preferences while the file is still held: OK can't replace what is there.
            using (Hold()) Preferences(form, dialog => dialog.AcceptButton!.PerformClick());
            Expect(File.ReadAllText(path) == before, "OK doesn't save the defaults over a file that couldn't be read");
            Expect(settings.Unreadable && Warnings() == 1, "the warning stays while the file can't be read");

            // Once it is free, what was saved comes back, and is kept by OK.
            Preferences(form, dialog =>
            {
                Expect(!Theme.IsDark && Theme.CurrentTint.Name == "Sky", "Preferences opens with the saved look");
                dialog.AcceptButton!.PerformClick();
            });
            Expect(AppSettings.Load(path) is { DarkTheme: false, Accent: "Sky" } && !Theme.IsDark, "OK keeps the saved look");
            Expect(Warnings() == 0, "the warning goes once the preferences are back");
            form.Close();

            using var normal = new MainForm(null, checkForUpdates: false, settings: AppSettings.Load(path)) { Opacity = 0, ShowInTaskbar = false };
            normal.Show();
            Application.DoEvents();
            Expect(normal.toasts.Count == 0, "no warning when the preferences were read");
        }
        finally
        {
            Theme.Apply(startDark, startAccent);
            try { Directory.Delete(folder, recursive: true); } catch (IOException) { }
        }

        return errors;

        static void Preferences(MainForm form, Action<PreferencesDialog> act)
        {
            using var timer = new System.Windows.Forms.Timer { Interval = 20 };
            timer.Tick += (_, _) =>
            {
                if (Application.OpenForms.OfType<PreferencesDialog>().FirstOrDefault(open => open.Visible) is not { } dialog) return;
                timer.Stop();
                act(dialog);
            };
            timer.Start();
            form.ShowPreferences();
        }
    }
}
