namespace VideoTrimmer;

// The Help menu: the Help window (F1), the links to VideoTrimmer on GitHub and warmbutter.com, updates, and About.
public sealed partial class MainForm
{
    HelpWindow? help;

    IEnumerable<ToolStripItem> HelpItems()
    {
        yield return Tip(Menus.Item("VideoTrimmer Help", false, () => ShowHelp(), "F1"), "The guide and the frequently asked questions, searchable, without needing the internet");
        yield return Menus.Item("Frequently asked questions", false, () => ShowHelp(HelpContent.FaqAnchor));
        yield return Menus.Item("Keyboard shortcuts", false, ShowShortcuts);
        yield return Menus.Separator();
        yield return Tip(Menus.Item("Report a problem…", false, () => OpenPage(this, HelpLinks.ReportProblem)), "Open a new issue on GitHub, with your VideoTrimmer and Windows versions filled in");
        yield return Tip(Menus.Item("What's new", false, () => OpenPage(this, HelpLinks.WhatsNew)), "The changes in each version, on GitHub");
        yield return Menus.Item("VideoTrimmer on GitHub", false, () => OpenPage(this, HelpLinks.Repository));
        yield return Tip(Menus.Item("Warm Butter Design website", false, () => OpenPage(this, HelpLinks.WarmButter)), "warmbutter.com");
        yield return Menus.Separator();
        yield return Menus.Item(UpdateLabel, false, OnUpdateClick, enabled: !updateCheckAsked);
        yield return Menus.Item("About VideoTrimmer", false, ShowAbout);

        static ToolStripMenuItem Tip(ToolStripMenuItem item, string text)
        {
            item.ToolTipText = item.AccessibleDescription = text;
            return item;
        }
    }

    /// <summary>Opens the Help window, or brings it forward, at the topic holding <paramref name="anchor"/> when one is given.</summary>
    void ShowHelp(string? anchor = null)
    {
        if (help is null)
        {
            help = new HelpWindow(this, places, OpenPage) { Opacity = Opacity };
            help.FormClosed += (_, _) => help = null;
            help.Show(this);
        }
        else
        {
            if (help.WindowState == FormWindowState.Minimized) help.WindowState = FormWindowState.Normal;
            help.Activate();
        }

        if (anchor is not null) help.ShowTopic(anchor);
    }

    /// <summary>Opens a page in the browser, or shows its address when the browser can't be opened.</summary>
    void OpenPage(IWin32Window owner, string address)
    {
        try { updateSource.OpenLink(address); }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException or FileNotFoundException)
        {
            // What a report is filled in with makes the address too long to read or type.
            MessageBox.Show(owner, $"VideoTrimmer couldn't open your web browser.\n\n{address.Split('?')[0]}", "VideoTrimmer Help", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    internal static string AboutText =>
        $"VideoTrimmer {UpdateService.CurrentVersion}\nWarm Butter Design\n\n" +
        "Cuts a video down to the parts you want to keep, using FFmpeg for the video and NAudio for playback sound.\n\n" +
        "Copyright (c) 2026 Dan Goldwasser. Free and open source under the MIT License.\n\n" +
        $"{HelpLinks.WarmButter}\n{HelpLinks.Repository}";

    static GlassCard AboutCard() => MessageBox.Create(AboutText, "About VideoTrimmer", MessageBoxButtons.OK, MessageBoxIcon.Information);

    void ShowAbout()
    {
        using var card = AboutCard();
        card.Opacity = Opacity;
        card.ShowDialog(this);
    }
}
