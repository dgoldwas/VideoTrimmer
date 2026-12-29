using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace VideoTrimmer;

/// <summary>One page of the Help window: a <c>###</c> section of docs/HELP.md.</summary>
sealed record HelpTopic(string Group, string Title, string Body)
{
    /// <summary>The GitHub anchors of the section and of the headings inside it, so links into it can find it.</summary>
    public IReadOnlyList<string> Anchors { get; } = [HelpContent.Slug(Title), .. HelpContent.Headings(Body).Select(HelpContent.Slug)];
    public string SearchText { get; } = Title + "\n" + HelpContent.Plain(Body);
}

/// <summary>
/// The Help window's topics, read from docs/HELP.md, which is built into the program, so Help works offline and says the
/// same as the GitHub page.
/// </summary>
static partial class HelpContent
{
    public const string Questions = "Questions", FaqAnchor = "questions", ShortcutsAnchor = "keyboard-shortcuts";
    public const string File = "docs/HELP.md";

    static IReadOnlyList<HelpTopic>? topics;
    public static IReadOnlyList<HelpTopic> Topics => topics ??= Load();

    static IReadOnlyList<HelpTopic> Load()
    {
        using var stream = typeof(HelpContent).Assembly.GetManifestResourceStream("HELP.md");
        if (stream is null) return [];
        using var reader = new StreamReader(stream, Encoding.UTF8);
        return Parse(reader.ReadToEnd());
    }

    /// <summary><c>##</c> starts a group and <c>###</c> a topic; what comes before the first topic is for GitHub only.</summary>
    internal static IReadOnlyList<HelpTopic> Parse(string markdown)
    {
        var list = new List<HelpTopic>();
        string group = "", title = "";
        var body = new StringBuilder();
        void Finish()
        {
            if (title.Length > 0) list.Add(new HelpTopic(group, title, body.ToString().Trim('\n')));
            title = "";
            body.Clear();
        }

        foreach (var line in markdown.ReplaceLineEndings("\n").Split('\n'))
        {
            if (line.StartsWith("## "))
            {
                Finish();
                group = line[3..].Trim();
            }
            else if (line.StartsWith("### "))
            {
                Finish();
                title = line[4..].Trim();
            }
            else if (title.Length > 0) body.Append(line).Append('\n');
        }

        Finish();
        return list;
    }

    /// <summary>The topic that holds a GitHub heading anchor. A group's own anchor is its first topic.</summary>
    public static HelpTopic? Find(string anchor)
    {
        anchor = anchor.TrimStart('#').ToLowerInvariant();
        return Topics.FirstOrDefault(topic => topic.Anchors.Contains(anchor)) ?? Topics.FirstOrDefault(topic => Slug(topic.Group) == anchor);
    }

    public static IEnumerable<string> Headings(string body) => body.Split('\n').Where(line => line.StartsWith("#### ")).Select(line => line[5..].Trim());

    /// <summary>The anchor GitHub gives a heading: lower case, punctuation dropped, spaces as hyphens.</summary>
    public static string Slug(string heading) =>
        string.Concat(heading.Trim().ToLowerInvariant().Where(c => char.IsLetterOrDigit(c) || c is '-' or '_' or ' ')).Replace(' ', '-');

    /// <summary>The words without their Markdown: no asterisks, back quotes or link addresses.</summary>
    public static string Plain(string markdown) => LinkPattern().Replace(markdown, "$1").Replace("**", "").Replace("`", "");

    [GeneratedRegex(@"\[([^\]]+)\]\(([^)\s]+)\)")]
    public static partial Regex LinkPattern();
}

/// <summary>Where Help sends people on the web.</summary>
static class HelpLinks
{
    public const string Repository = "https://github.com/" + UpdateService.Repository;
    public const string WarmButter = "https://warmbutter.com";
    /// <summary>The repository has no CHANGELOG.md, so the changes in each version are on its releases page.</summary>
    public const string WhatsNew = UpdateService.Releases;
    public const string NewIssue = Repository + "/issues/new";

    /// <summary>A new GitHub issue with the versions a report needs already filled in. The person sends it, or doesn't.</summary>
    public static string ReportProblem => NewIssue + "?body=" + Uri.EscapeDataString(
        "**What happened**\n\n\n**What you expected to happen**\n\n\n**How to make it happen**\n\n1. \n\n" +
        $"---\nVideoTrimmer {UpdateService.CurrentVersion} · {RuntimeInformation.OSDescription.Trim()} · {RuntimeInformation.OSArchitecture}");

    /// <summary>The page behind a link in the help: a web page as it is, anything else a file in the repository.</summary>
    public static string Page(string target) => target.StartsWith("https://") ? target
        : target.StartsWith('#') ? $"{Repository}/blob/main/{HelpContent.File}{target}"
        : target.StartsWith("../") ? $"{Repository}/blob/main/{target[3..]}"
        : $"{Repository}/blob/main/docs/{target}";
}
