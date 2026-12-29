using System.IO;
using VideoTrimmer;

var folder = Directory.CreateTempSubdirectory();
try
{
    var path = Path.Combine(folder.FullName, "windows.json");
    var places = new WindowPlaces(path);
    var place = new WindowPlace { Width = 800, Height = 600, Dpi = 96 };
    void Save(string name) => places.Save(name, place);
    bool Found(string name) => places.Find(name)?.Width == 800;

    Save("main");
    Hold(path, FileShare.None, () => Check(Found("main"), "read"));
    Hold(path, FileShare.Read, () => Save("help"));
    Check(Found("help"), "replace");
    Hold(path, FileShare.None, () => Save("prefs"));
    Check(Found("main") && Found("prefs"), "merge");
    var before = File.ReadAllText(path);
    using (File.Open(path, FileMode.Open, FileAccess.Read, FileShare.None)) Save("blocked");
    Check(File.ReadAllText(path) == before, "persistent lock");
    Parallel.Invoke(() => Save("first"), () => Save("second"));
    Check(Found("first") && Found("second"), "two windows");
    foreach (var damage in new[] { "", "{" })
    {
        File.WriteAllText(path, damage);
        Check(!Found("main"), "damaged");
    }
}
finally { folder.Delete(true); }

static void Hold(string path, FileShare share, Action action)
{
    using var held = File.Open(path, FileMode.Open, FileAccess.Read, share);
    var release = new Thread(() => { Thread.Sleep(60); held.Dispose(); });
    release.Start();
    try { action(); }
    finally { release.Join(); }
}

static void Check(bool ok, string name)
{
    Console.WriteLine($"{name}: {ok}");
    if (!ok) Environment.ExitCode = 1;
}
