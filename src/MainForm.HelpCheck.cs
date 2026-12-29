using System.Text.RegularExpressions;

namespace VideoTrimmer;

// The self-check of the Help menu, the Help window and its text. No page is opened: the browser is a list here.
public sealed partial class MainForm
{
    internal static IReadOnlyList<string> HelpSelfCheck()
    {
        var errors = new List<string>();
        void Expect(bool condition, string message)
        {
            if (!condition) errors.Add("help: " + message);
        }

        CheckHelpText(Expect);
        var opened = new List<string>();
        using var form = new MainForm(null, checkForUpdates: false) { Opacity = 0, ShowInTaskbar = false };
        form.updateSource = new UpdateSource { OpenLink = opened.Add };
        form.Show();
        Application.DoEvents();

        // The menu: the same items in the same order in every Warm Butter app, and the update command only here.
        var items = form.HelpItems().ToList();
        Expect(string.Join(" / ", items.Select(item => item is ToolStripSeparator ? "-" : item.Text)) == "VideoTrimmer Help / Frequently asked questions / Keyboard shortcuts / - / "
            + "Report a problem… / What's new / VideoTrimmer on GitHub / Warm Butter Design website / - / Check for Updates… / About VideoTrimmer", "the Help menu has its items in order");
        Expect(items.OfType<ToolStripMenuItem>().All(item => item.Enabled && item.ShortcutKeyDisplayString == (item == items[0] ? "F1" : null)), "every item is on, and only Help shows a key");
        Expect(form.topBar.Menu.Items[^1] == form.topBar.HelpMenu, "Help is the last menu");
        Expect(!form.FileItems().Concat(form.EditItems()).Any(item => item.Text?.Contains("pdate") == true), "no other menu has the update command");
        void Choose(string text) => form.HelpItems().OfType<ToolStripMenuItem>().First(item => item.Text == text).PerformClick();

        Choose("What's new");
        Choose("VideoTrimmer on GitHub");
        Choose("Warm Butter Design website");
        Choose("Report a problem…");
        Expect(opened.Take(3).SequenceEqual(["https://github.com/dgoldwas/VideoTrimmer/releases", "https://github.com/dgoldwas/VideoTrimmer", "https://warmbutter.com"]), "the web items open their pages");
        var report = Uri.UnescapeDataString(opened[^1]);
        Expect(opened.Count == 4 && opened[^1].StartsWith("https://github.com/dgoldwas/VideoTrimmer/issues/new?body=") && Uri.TryCreate(opened[^1], UriKind.Absolute, out _) && opened[^1].All(char.IsAscii)
            && report.Contains($"VideoTrimmer {UpdateService.CurrentVersion} · Microsoft Windows {Environment.OSVersion.Version.Major}.") && Regex.IsMatch(report, " · (X64|Arm64)$"), $"a report is filled in: {report}");

        // F1 opens Help, also from a text box, and only one window.
        var key = new Message();
        Expect(form.ProcessCmdKey(ref key, Keys.F1) && form.help is { Visible: true }, "F1 opens the Help window");
        var help = form.help!;
        Expect(help.Text == "VideoTrimmer Help" && !help.Modal && help.CurrentTitle == HelpContent.Topics[0].Title, "Help opens on its first topic and leaves the app usable");
        Choose("Frequently asked questions");
        Expect(form.help == help && help.CurrentTitle == HelpContent.Topics.First(topic => topic.Group == HelpContent.Questions).Title, "the questions open in the same window");
        help.WindowState = FormWindowState.Minimized;
        Choose("VideoTrimmer Help");
        Expect(help.WindowState == FormWindowState.Normal, "a minimized Help comes back");
        help.CheckWindow(Expect, opened);
        Expect(form.help is null, "closing Help lets it open again");
        form.ShowHelp();
        Expect(form.help is { } next && next != help, "Help opens a second time");
        form.help!.Close();

        // Dialogs, answered by a timer because they wait for one.
        string Answer(Action open)
        {
            var said = "";
            using var timer = new System.Windows.Forms.Timer { Interval = 50 };
            timer.Tick += (_, _) =>
            {
                if (form.OpenWindows().OfType<GlassCard>().FirstOrDefault() is not { } card) return;
                said = card.GetType().Name + "|" + card.Text + "|" + card.AccessibleDescription;
                card.Close();
            };
            timer.Start();
            open();
            return said;
        }

        form.updateSource = new UpdateSource { OpenLink = _ => throw new System.ComponentModel.Win32Exception(1155) };
        Expect(Answer(() => Choose("Report a problem…")) == "GlassCard|VideoTrimmer couldn't open your web browser.|https://github.com/dgoldwas/VideoTrimmer/issues/new", "without a browser the address is shown");
        Expect(Answer(() => Choose("Warm Butter Design website")).EndsWith("|https://warmbutter.com"), "without a browser every item shows its address");
        var shortcuts = Answer(() => Choose("Keyboard shortcuts"));
        Expect(shortcuts.StartsWith("ShortcutsDialog|"), $"Keyboard shortcuts opens the sheet, not {shortcuts}");
        var about = Answer(() => Choose("About VideoTrimmer"));
        Expect(about.StartsWith("GlassCard|About VideoTrimmer|VideoTrimmer " + UpdateService.CurrentVersion) && new[] { "Warm Butter Design", "Copyright", "MIT License", "https://warmbutter.com", HelpLinks.Repository }.All(about.Contains), $"About says what it must: {about}");
        form.Close();
        return errors;
    }

    /// <summary>The text against the app: every link, menu command and shortcut it names must exist.</summary>
    static void CheckHelpText(Action<bool, string> expect)
    {
        var topics = HelpContent.Topics;
        expect(topics.Select(topic => topic.Group).Distinct().SequenceEqual(["Start here", HelpContent.Questions, "Using VideoTrimmer", "If something goes wrong"]), "the topics are in their groups");
        expect(topics.All(topic => topic.Body.Length > 100) && topics.SelectMany(topic => topic.Anchors).GroupBy(anchor => anchor).All(same => same.Count() == 1), "every topic has text and every heading its own anchor");
        using var form = new MainForm(null, checkForUpdates: false);
        var commands = new Dictionary<string, string[]>
        {
            ["File"] = form.FileItems().Select(item => item.Text ?? "").ToArray(),
            ["Edit"] = form.EditItems().Select(item => item.Text ?? "").ToArray(),
            ["Help"] = form.HelpItems().Select(item => item.Text ?? "").ToArray(),
        };
        foreach (var topic in topics)
        {
            foreach (Match link in HelpContent.LinkPattern().Matches(topic.Body))
                expect(link.Groups[2].Value is var target && (target.StartsWith("https://") || target.StartsWith('#') && topics.Any(other => other.Anchors.Contains(target[1..]))), $"{topic.Title}: the link to {link.Groups[2].Value} goes nowhere");
            foreach (Match command in Regex.Matches(topic.Body, @"\*\*(\w+) → ([^*]+)\*\*"))
                expect(commands.TryGetValue(command.Groups[1].Value, out var names) && names.Contains(command.Groups[2].Value), $"{topic.Title}: there is no {command.Value}");
        }

        var keys = HelpContent.Find(HelpContent.ShortcutsAnchor)!.Body;
        foreach (var row in ShortcutsDialog.Rows)
            foreach (var name in Regex.Split(row.Keys, @"\s+and\s+").SelectMany(part => Regex.Split(part, @"(?<=\S),\s+")))
                expect(keys.Contains($"`{name}`"), $"the shortcuts topic is missing {name}");
        foreach (var item in form.FileItems().Concat(form.EditItems()).OfType<ToolStripMenuItem>())
            expect(item.ShortcutKeyDisplayString is not { } name || name is "Alt+F4" || keys.Contains($"`{(name == "Del" ? "Delete" : name)}`"), $"the shortcuts topic is missing {item.Text}'s key");
    }
}

sealed partial class HelpWindow
{
    internal string? CurrentTitle => current?.Title;

    /// <summary>Goes through the open window: every topic, its links, the search and its keys. Closes it at the end.</summary>
    internal void CheckWindow(Action<bool, string> expect, List<string> opened)
    {
        void Press(Keys key)
        {
            var message = new Message();
            ProcessCmdKey(ref message, key);
        }

        foreach (var topic in HelpContent.Topics)
        {
            Pick(shown.ToList().IndexOf(topic));
            var text = page.Text;
            expect(text.StartsWith(topic.Title + "\n") && !text.Contains("**") && !text.Contains('`') && !text.Contains("](") && !text.Contains("####"), $"{topic.Title} is drawn without its Markdown");
            var links = HelpContent.LinkPattern().Matches(topic.Body);
            expect(links.Count == page.Links.Count && page.Links.Zip(links).All(pair => text.Substring(pair.First.Start, pair.First.Length) == pair.Second.Groups[1].Value && pair.First.Target == pair.Second.Groups[2].Value), $"{topic.Title}'s links are where its text has them");
            foreach (var anchor in topic.Anchors)
                expect(ShowTopic("#" + anchor) && current == topic, $"#{anchor} opens {topic.Title}");
        }

        // A link is under the pointer on its words and not beside them.
        ShowTopic("get-started");
        var link = page.Links[0];
        var at = page.GetPositionFromCharIndex(link.Start + 2);
        expect(page.LinkAt(new Point(at.X + 1, at.Y + S(6))) == link && page.LinkAt(new Point(at.X + 1, at.Y - S(12))) != link, "a link is found under the pointer");
        OpenLink(link.Target);
        expect(HelpContent.Find(link.Target) == current, "a link to a topic stays in the window");
        opened.Clear();
        OpenLink("https://github.com/dgoldwas/VideoTrimmer/releases");
        OpenLink("../LICENSE");
        foreach (var button in links) button.PerformClick();
        expect(opened.SequenceEqual(["https://github.com/dgoldwas/VideoTrimmer/releases", "https://github.com/dgoldwas/VideoTrimmer/blob/main/LICENSE",
            HelpLinks.ReportProblem, HelpLinks.WhatsNew, HelpLinks.Repository, HelpLinks.WarmButter]), "other links open in the browser");
        expect(string.Join("|", links.Select(button => button.Text)) == "Report a problem…|What's new|VideoTrimmer on GitHub|Warm Butter Design", "the web links are at the bottom left");

        // Search: every word must be there, in any case, and Esc clears it before it closes the window.
        search.Box.Focus();
        search.Box.Text = "KEYFRAME exact";
        expect(shown.Count > 0 && shown.Count < HelpContent.Topics.Count && shown.All(topic => topic.SearchText.Contains("keyframe", StringComparison.OrdinalIgnoreCase) && topic.SearchText.Contains("exact", StringComparison.OrdinalIgnoreCase)), "a search lists the topics with every word");
        expect(shown.Contains(current!) && list.Items.Length == shown.Count, "a search shows one of its topics");
        page.Select(page.Text.IndexOf("keyframe", StringComparison.OrdinalIgnoreCase), 8);
        expect(page.SelectionBackColor.ToArgb() != page.BackColor.ToArgb(), "a searched word is marked");
        var before = list.SelectedIndex;
        search.Box.Focus();
        if (search.Box.Focused)
        {
            Press(Keys.Down);
            expect(list.SelectedIndex == Math.Min(before + 1, shown.Count - 1), "Down in the search box goes to the next topic");
        }

        var kept = current;
        search.Box.Text = "zzqx";
        expect(shown.Count == 0 && list.Items.Length == 0 && current == kept, "a search that finds nothing keeps the page");
        ShowTopic("updates");
        expect(search.Box.TextLength == 0 && CurrentTitle == "Updates", "opening a topic the search hides clears the search");
        search.Box.Text = "zoom";
        search.Box.Focus();
        if (search.Box.Focused)
        {
            Press(Keys.Escape);
            expect(search.Box.TextLength == 0 && Visible, "Esc clears the search first");
        }
        else expect(false, "the search box takes the focus");

        // The hint is drawn while the empty box has the caret: the box has more than its background in it.
        using (var picture = new Bitmap(search.Box.Width, search.Box.Height))
        {
            search.Box.DrawToBitmap(picture, new Rectangle(Point.Empty, picture.Size));
            var ink = Enumerable.Range(0, Math.Min(S(80), picture.Width)).Any(x => Enumerable.Range(0, picture.Height).Any(y => Math.Abs(picture.GetPixel(x, y).G - search.Box.BackColor.G) > 60));
            expect(search.Box.Focused && ink, "the search box shows its hint while focused and empty");
        }

        // At the smallest size everything still has room.
        Size = MinimumSize;
        expect(side.Controls.Cast<Control>().All(control => side.ClientRectangle.Contains(control.Bounds)
            && !side.Controls.Cast<Control>().Any(other => other != control && other.Bounds.IntersectsWith(control.Bounds))), "the smallest window has room for its left side");
        ScrollEnds(expect);
        var (dark, accent) = (Theme.IsDark, Theme.CurrentTint.Name);
        Theme.Apply(!dark, accent);
        expect(page.BackColor.GetBrightness() > 0.5 == dark && BackColor == Theme.Dialog, "an open Help follows a switch of theme");
        Theme.Apply(dark, accent);
        Press(Keys.Escape);
        expect(IsDisposed || !Visible, "Esc closes the window");
    }

    void ScrollEnds(Action<bool, string> expect)
    {
        foreach (var index in new[] { shown.Count - 1, 0 })
        {
            Pick(index);
            expect(list.SelectedInView, $"the list scrolls to {current!.Title}");
        }
    }
}
