using System.Text.Json;

namespace VideoTrimmer;

/// <summary>The choices VideoTrimmer remembers between runs, kept in <c>%LOCALAPPDATA%\VideoTrimmer\settings.json</c>.</summary>
sealed class AppSettings
{
    static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    public bool DarkTheme { get; set; } = true;
    /// <summary>The tint color's name, one of <see cref="Theme.Tints"/>. Files keep the key it has always had.</summary>
    public string Accent { get; set; } = Theme.Tints[0].Name;

    public static string DefaultPath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "VideoTrimmer", "settings.json");

    /// <summary>
    /// There is a file, but it stayed busy or refused, so these are the defaults and not what was saved. They are never
    /// written over it.
    /// </summary>
    internal bool Unreadable { get; private set; }

    /// <summary>The file these came from, where they are read and saved again unless another is named.</summary>
    string? source;

    /// <summary>The saved settings, or the defaults when there are none or the file can't be read. A busy file is tried again briefly.</summary>
    public static AppSettings Load(string? path = null)
    {
        path ??= DefaultPath;
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                var loaded = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(path), Options) ?? new AppSettings();
                loaded.source = path;
                loaded.Accent = Theme.FindTint(loaded.Accent).Name;
                return loaded;
            }
            catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException or JsonException)
            {
                return new AppSettings { source = path };
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                if (attempt == 9) return new AppSettings { source = path, Unreadable = true };
                Thread.Sleep(20);
            }
        }
    }

    /// <summary>Reads the file again when it couldn't be read before. Returns true when these are now the saved settings.</summary>
    public bool Recover()
    {
        if (!Unreadable || Load(source) is not { Unreadable: false } saved) return false;
        (DarkTheme, Accent, Unreadable) = (saved.DarkTheme, saved.Accent, false);
        return true;
    }

    /// <summary>
    /// Writes the settings, replacing the file whole. A busy file is tried again briefly. Returns false when it can't be
    /// written, or holds settings that couldn't be read.
    /// </summary>
    public bool Save(string? path = null)
    {
        if (Unreadable) return false;
        path ??= source ?? DefaultPath;
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                var temporary = path + ".tmp";
                File.WriteAllText(temporary, JsonSerializer.Serialize(this, Options));
                File.Move(temporary, path, overwrite: true);
                return true;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                if (attempt == 9) return false;
                Thread.Sleep(20);
            }
        }
    }

    public static IReadOnlyList<string> SelfCheck()
    {
        var errors = new List<string>();
        void Expect(bool condition, string message)
        {
            if (!condition) errors.Add(message);
        }

        var folder = Path.Combine(Path.GetTempPath(), "vt-settings-check-" + Guid.NewGuid().ToString("N"));
        var path = Path.Combine(folder, "settings.json");
        try
        {
            var missing = Load(path);
            Expect(missing.DarkTheme && missing.Accent == "Butter", "no file means dark with the first tint");
            Expect(new AppSettings { DarkTheme = false, Accent = "Sky" }.Save(path), "settings are saved");
            var loaded = Load(path);
            Expect(!loaded.DarkTheme && loaded.Accent == "Sky", "saved settings come back");

            // Another program holds the file: briefly, then for longer than the tries to read and write it.
            T Held<T>(FileShare share, Func<T> action)
            {
                using var held = File.Open(path, FileMode.Open, FileAccess.Read, share);
                var release = new Thread(() => { Thread.Sleep(60); held.Dispose(); });
                release.Start();
                try { return action(); }
                finally { release.Join(); }
            }

            Expect(Held(FileShare.None, () => Load(path)) is { DarkTheme: false, Accent: "Sky", Unreadable: false }, "a briefly busy file is read");
            Expect(Held(FileShare.Read, () => new AppSettings { DarkTheme = false, Accent = "Mint" }.Save(path)) && Load(path).Accent == "Mint", "a briefly busy file is written");
            var before = File.ReadAllText(path);
            AppSettings blocked;
            using (File.Open(path, FileMode.Open, FileAccess.Read, FileShare.None))
            {
                blocked = Load(path);
                Expect(blocked is { DarkTheme: true, Accent: "Butter", Unreadable: true } && !blocked.Recover(), "a file that stays busy means the defaults for now");
            }

            Expect(!blocked.Save(path) && File.ReadAllText(path) == before, "the defaults are not saved over a file that couldn't be read");
            Expect(blocked.Recover() && blocked is { DarkTheme: false, Accent: "Mint" }, "the saved settings come back once the file can be read");
            blocked.Accent = "Sky";
            Expect(blocked.Save(path) && Load(path) is { DarkTheme: false, Accent: "Sky" }, "settings read later can be saved again");
            File.WriteAllText(path, "{ not json");
            Expect(Load(path).DarkTheme, "a damaged file falls back to the defaults");
            File.WriteAllText(path, """{"DarkTheme":true,"Accent":"Chartreuse"}""");
            Expect(Load(path).Accent == "Butter", "an unknown tint falls back to the first");
            foreach (var tint in Theme.Tints)
            {
                File.WriteAllText(path, $$"""{"DarkTheme":false,"Accent":"{{tint.Name}}"}""");
                Expect(Load(path) is { DarkTheme: false, Unreadable: false } old && old.Accent == tint.Name, $"a file from an earlier version keeps {tint.Name}");
            }
        }
        finally
        {
            try { Directory.Delete(folder, recursive: true); } catch (IOException) { }
        }

        return errors;
    }
}
