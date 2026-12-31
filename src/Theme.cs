using System.Drawing.Text;
using System.Globalization;

namespace VideoTrimmer;

/// <summary>
/// Colors and fonts, with WB Tunes' values so the apps match. The window is the plain neutral color WB Tunes uses where
/// Windows' Mica isn't available; panels and controls are flat translucent fills over it, so nothing is blurred at paint
/// time. It isn't Mica itself because these controls draw with GDI, which leaves text and text boxes without the
/// transparency that Mica needs. The colors come in a light and a dark theme with one of several tints, chosen in
/// Preferences; <see cref="Apply"/> switches them and raises <see cref="Changed"/>. The video's surround and whatever sits
/// on the video itself (cut shading, timecode tags, the playhead) stay the same in both.
/// </summary>
static class Theme
{
    /// <summary>A tint, which gives the accent: its fill in the dark theme, its fill in the light theme, and a darker ink for lines and icons on light surfaces.</summary>
    public sealed record Tint(string Name, Color Dark, Color LightFill, Color LightInk);

    /// <summary>The same tints as WB Tunes, so the apps match.</summary>
    public static readonly Tint[] Tints =
    [
        new("Butter", Hex(0xF5C451), Hex(0xF5C451), Hex(0x8F6400)),
        new("Graphite", Hex(0xE6E6E6), Hex(0x2B2B2B), Hex(0x2B2B2B)),
        new("Sky", Hex(0x6CB6FF), Hex(0x3B82D9), Hex(0x2F6FC0)),
        new("Mint", Hex(0x7FD1A6), Hex(0x3FA676), Hex(0x2B7F57)),
        new("Rose", Hex(0xF29BB0), Hex(0xD9577A), Hex(0xB8405F)),
        new("Violet", Hex(0xB9A4F5), Hex(0x7C62D6), Hex(0x6A4FC8)),
        new("Coral", Hex(0xFF9B7A), Hex(0xE5673F), Hex(0xC2502C)),
    ];

    public static Tint FindTint(string? name) => Tints.FirstOrDefault(t => string.Equals(t.Name, name, StringComparison.OrdinalIgnoreCase)) ?? Tints[0];

    public static bool IsDark { get; private set; } = true;
    public static Tint CurrentTint { get; private set; } = Tints[0];

    /// <summary>Raised after <see cref="Apply"/> changes the colors. Cached brushes rebuild on it, and the window repaints.</summary>
    public static event Action? Changed;

    public static Color Base { get; private set; }
    public static Color Text { get; private set; }
    public static Color Muted { get; private set; }
    public static Color Faint { get; private set; }
    /// <summary>The one accent: selection, the primary button, the trim handles. Labels on it use <see cref="OnAccent"/>.</summary>
    public static Color Accent { get; private set; }
    public static Color OnAccent { get; private set; }
    /// <summary>The accent for thin lines and icons on the window itself, where the light theme needs it darker to show.</summary>
    public static Color AccentInk { get; private set; }
    /// <summary>Status only: done and ready.</summary>
    public static Color Good { get; private set; }
    /// <summary>Cancel, remove and errors.</summary>
    public static Color Caution { get; private set; }

    public static Color PanelFill { get; private set; }
    public static Color PanelBorder { get; private set; }
    public static Color ControlFill { get; private set; }
    public static Color ControlHover { get; private set; }
    public static Color ControlPressed { get; private set; }
    public static Color Selected { get; private set; }
    public static Color Hairline { get; private set; }
    /// <summary>Outlines: key caps and the switch.</summary>
    public static Color Outline { get; private set; }
    /// <summary>What a progress line runs in, and unmarked badges.</summary>
    public static Color Track { get; private set; }
    public static Color ScrollThumb { get; private set; }
    /// <summary>A selected row: the accent, thin enough to read on.</summary>
    public static Color RowSelected { get; private set; }
    /// <summary>The solid layer that content lies on, such as the filmstrip.</summary>
    public static Color Well { get; private set; }
    public static Color WellBorder { get; private set; }
    /// <summary>Around the picture: neutral and dark in both themes, so the window's color doesn't change how the video looks.</summary>
    public static readonly Color VideoSurround = Hex(0x121214);
    /// <summary>Menus sit over video and thumbnails, so they are opaque.</summary>
    public static Color Menu { get; private set; }
    public static Color MenuBorder { get; private set; }
    /// <summary>The window's one-pixel border, drawn by Windows.</summary>
    public static Color WindowBorder { get; private set; }

    // Controls, dialogs and toasts, with WB Tunes' values so the apps match.
    /// <summary>Paragraphs in dialogs, and a button's label while it is pressed.</summary>
    public static Color Body { get; private set; }
    /// <summary>The words under the heading of the update window.</summary>
    public static Color Secondary { get; private set; }
    /// <summary>The solid card behind dialogs and Preferences.</summary>
    public static Color Dialog { get; private set; }
    public static Color DialogBorder { get; private set; }
    public static Color Toast { get; private set; }
    public static Color ToastBorder { get; private set; }
    /// <summary>The button that confirms replacing or deleting something. Its label is white.</summary>
    public static Color DangerFill { get; private set; }
    /// <summary>A button that can't be used now.</summary>
    public static Color Disabled { get; private set; }
    /// <summary>Text boxes: the see-through field fill worked out over a panel, since a text box must be opaque.</summary>
    public static Color Field { get; private set; }
    public static Color FieldFocused { get; private set; }
    /// <summary>Dropdowns, which are painted and so can be see-through.</summary>
    public static Color DropdownFill { get; private set; }
    public static Color FieldBorder { get; private set; }
    public static Color BorderHover { get; private set; }
    public static Color SegmentFill { get; private set; }
    public static Color TabHover { get; private set; }
    public static Color TabSelected { get; private set; }
    /// <summary>The bar beside the selected side tab: the accent, or near-black on light, where a pale accent would vanish.</summary>
    public static Color SelectionMark { get; private set; }
    /// <summary>A menu's name in the menu bar while the pointer is on it or it is open.</summary>
    public static Color MenuBarHover { get; private set; }
    /// <summary>The chip behind the app's name in the top bar, the same see-through dark in both themes.</summary>
    public static readonly Color NameChip = Color.FromArgb(0xB8, 13, 15, 19);
    public static readonly Color NameText = Color.FromArgb(242, 244, 248);
    /// <summary>The bold half of the app's name. Its chip is dark in both themes, so it takes the accent meant for dark.</summary>
    public static Color NameAccent => CurrentTint.Dark;

    static Dictionary<Color, Color> remap = new();

    // Before any setting is read the window is dark with the first tint, as it has always been.
    static Theme() => Set(dark: true, Tints[0]);

    /// <summary>Switches to the light or dark theme with the named tint and raises <see cref="Changed"/> if anything changed.</summary>
    public static void Apply(bool dark, string? tintName)
    {
        var tint = FindTint(tintName);
        if (dark == IsDark && tint == CurrentTint) return;
        var before = Roles();
        Set(dark, tint);
        var after = Roles();
        remap = new Dictionary<Color, Color>();
        for (var i = 0; i < before.Length; i++) remap.TryAdd(before[i], after[i]);
        Changed?.Invoke();
    }

    /// <summary>
    /// The color that replaces <paramref name="color"/> after the last <see cref="Apply"/>, when it was one of the theme's
    /// colors; otherwise the color itself. Used to bring controls' ForeColor and BackColor along with a switch.
    /// </summary>
    public static Color Remap(Color color) => remap.TryGetValue(color, out var replacement) ? replacement : color;

    /// <summary>Brings <paramref name="root"/> and its children along with the last switch: colors set from the theme are replaced.</summary>
    public static void Recolor(Control root)
    {
        var fore = Remap(root.ForeColor);
        if (fore != root.ForeColor) root.ForeColor = fore;
        var back = Remap(root.BackColor);
        if (back != root.BackColor) root.BackColor = back;
        foreach (Control child in root.Controls) Recolor(child);
    }

    static Color[] Roles() =>
    [
        // The fields come first: they set a text box's BackColor, and on light they share white with other roles.
        Field, FieldFocused, Base, Text, Muted, Faint, Accent, OnAccent, AccentInk, Good, Caution, PanelFill, PanelBorder, ControlFill,
        ControlHover, ControlPressed, Selected, Hairline, Outline, Track, ScrollThumb, RowSelected, Well, WellBorder, Menu, MenuBorder,
        WindowBorder,
    ];

    static void Set(bool dark, Tint tint)
    {
        IsDark = dark;
        CurrentTint = tint;
        Accent = dark ? tint.Dark : tint.LightFill;
        AccentInk = dark ? tint.Dark : tint.LightInk;
        OnAccent = ReadableOn(Accent);
        DangerFill = Hex(0xC4453B);
        RowSelected = Alpha(Accent, dark ? 0x33 : 0x38);
        if (dark)
        {
            Base = Hex(0x1B1B1E);
            Text = Hex(0xF2F2F3);
            Body = Hex(0xD6D6DA);
            Muted = Secondary = Hex(0xB4B4BA);
            Faint = Hex(0x9A9AA2);
            Good = Hex(0x8FD6AE);
            Caution = Hex(0xFF9F96);
            PanelFill = White(0x0F);
            PanelBorder = White(0x17);
            ControlFill = White(0x12);
            ControlHover = White(0x1F);
            ControlPressed = White(0x0D);
            Selected = White(0x21);
            Hairline = White(0x12);
            Outline = White(0x29);
            Track = White(0x24);
            ScrollThumb = White(0x33);
            Well = Hex(0x222225);
            Menu = Hex(0x2C2C30);
            MenuBorder = Over(Menu, White(0x1F));
            Dialog = Hex(0x232326);
            DialogBorder = White(0x1A);
            Toast = Hex(0x343439);
            ToastBorder = White(0x24);
            Disabled = White(0x09);
            Field = Over(Over(Base, PanelFill), White(0x0F));
            FieldFocused = Over(Over(Base, PanelFill), White(0x17));
            DropdownFill = White(0x0F);
            FieldBorder = White(0x17);
            BorderHover = White(0x47);
            SegmentFill = White(0x0F);
            TabHover = White(0x0F);
            TabSelected = White(0x17);
            SelectionMark = AccentInk;
            MenuBarHover = White(0x1C);
        }
        else
        {
            Base = Hex(0xF0F0F3);
            Text = Hex(0x1B1B1E);
            Body = Hex(0x2C2C31);
            Muted = Secondary = Hex(0x55555C);
            Faint = Hex(0x6B6B73);
            Good = Hex(0x2E7D4F);
            Caution = Hex(0xB3261E);
            PanelFill = White(0x9E);
            PanelBorder = Black(0x14);
            ControlFill = Black(0x0D);
            ControlHover = Black(0x17);
            ControlPressed = Black(0x08);
            Selected = Color.White;
            Hairline = Black(0x12);
            Outline = Black(0x29);
            Track = Black(0x1F);
            ScrollThumb = Black(0x33);
            Well = Color.White;
            Menu = Hex(0xFCFCFD);
            MenuBorder = Over(Menu, Black(0x1A));
            Dialog = Hex(0xFBFBFC);
            DialogBorder = Black(0x17);
            Toast = Color.White;
            ToastBorder = Black(0x1F);
            Disabled = Black(0x08);
            Field = Color.White;
            FieldFocused = Color.White;
            DropdownFill = Color.White;
            FieldBorder = Black(0x1F);
            BorderHover = Black(0x4D);
            SegmentFill = Black(0x0D);
            TabHover = Black(0x0D);
            TabSelected = Black(0x12);
            SelectionMark = Text;
            MenuBarHover = Black(0x12);
        }

        WellBorder = Over(Base, DialogBorder);
        WindowBorder = Over(Base, Outline);
    }

    static Color White(int alpha) => Color.FromArgb(alpha, 255, 255, 255);
    static Color Black(int alpha) => Color.FromArgb(alpha, 0, 0, 0);

    /// <summary>The opaque color that see-through <paramref name="layer"/> makes on <paramref name="under"/>.</summary>
    public static Color Over(Color under, Color layer) => Mix(under, Alpha(layer, 255), layer.A / 255f);

    /// <summary>Near-black or white on <paramref name="fill"/>, by the same rule as WB Tunes.</summary>
    static Color ReadableOn(Color fill) => Luminance(fill) > 0.4 ? Hex(0x1A1A1C) : Color.White;

    /// <summary>The WCAG contrast ratio of two opaque colors, from 1 to 21.</summary>
    public static double Contrast(Color a, Color b)
    {
        var (la, lb) = (Luminance(a), Luminance(b));
        return (Math.Max(la, lb) + 0.05) / (Math.Min(la, lb) + 0.05);
    }

    static double Luminance(Color c)
    {
        static double Channel(int value)
        {
            var v = value / 255d;
            return v <= 0.03928 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);
        }

        return 0.2126 * Channel(c.R) + 0.7152 * Channel(c.G) + 0.0722 * Channel(c.B);
    }

    static Color Hex(int rgb) => Color.FromArgb((rgb >> 16) & 0xFF, (rgb >> 8) & 0xFF, rgb & 0xFF);

    public static IReadOnlyList<string> SelfCheck()
    {
        var errors = new List<string>();
        var (dark, tint) = (IsDark, CurrentTint);
        foreach (var theme in new[] { true, false })
        {
            foreach (var candidate in Tints)
            {
                Set(theme, candidate);
                var name = $"{candidate.Name} ({(theme ? "dark" : "light")})";
                // WB Tunes' white on the light theme's mid tones is the lowest, at about 3:1.
                if (Contrast(OnAccent, Accent) < 3) errors.Add($"{name}: labels on the accent are below 3:1");
                if (Contrast(Text, Over(Over(Base, PanelFill), RowSelected)) < 4.5) errors.Add($"{name}: text on a selected row is below 4.5:1");
                if (Contrast(AccentInk, Base) < 3) errors.Add($"{name}: the accent's lines are below 3:1 on the window");
                var chip = Mix(Base, Alpha(NameChip, 255), NameChip.A / 255f);
                if (Contrast(NameAccent, chip) < 3 || Contrast(NameText, chip) < 4.5) errors.Add($"{name}: the app's name is hard to read on its chip");
            }

            if (Contrast(Text, Base) < 7 || Contrast(Muted, Base) < 4.5 || Contrast(Faint, Base) < 4.5) errors.Add($"{(theme ? "dark" : "light")}: text contrast is too low");
            if (Contrast(Body, Dialog) < 7 || Contrast(Muted, Dialog) < 4.5 || Contrast(Secondary, Dialog) < 4.5 || Contrast(Text, Toast) < 7) errors.Add($"{(theme ? "dark" : "light")}: text contrast in dialogs and toasts is too low");
        }

        Set(dark, tint);
        if (FindTint("sky").Name != "Sky" || FindTint("nonsense") != Tints[0]) errors.Add("tint names are matched loosely and fall back to the first");
        return errors;
    }

    static readonly Dictionary<string, Font> fonts = new();
    static readonly HashSet<string> installed = Installed();
    static readonly string mono = installed.Contains("Cascadia Mono") ? "Cascadia Mono" : "Consolas";
    static readonly string strong = installed.Contains("Segoe UI Semibold") ? "Segoe UI Semibold" : "Segoe UI";
    static readonly string barText = installed.Contains("Segoe UI Variable Text") ? "Segoe UI Variable Text" : "Segoe UI";
    static readonly string barLight = new[] { "Segoe UI Variable Text Light", "Segoe UI Light" }.FirstOrDefault(installed.Contains) ?? "Segoe UI";

    /// <summary>Bold maps to Segoe UI Semibold, which reads calmer than the full bold on a dark window.</summary>
    public static Font Ui(float size, FontStyle style = FontStyle.Regular) => style == FontStyle.Bold
        ? Get(strong, size, strong == "Segoe UI" ? FontStyle.Bold : FontStyle.Regular)
        : Get("Segoe UI", size, style);

    /// <summary>The top bar's text: 13 px by default, with a true bold and light for the app's name.</summary>
    public static Font Bar(float size = 9.75f, FontStyle style = FontStyle.Regular) => Get(barText, size, style);

    public static Font BarLight(float size) => Get(barLight, size, FontStyle.Regular);

    /// <summary>Windows' own icon font, for the icons WB Tunes also uses: side tabs, dialogs and toasts.</summary>
    public static Font Glyph(float size) => Get(installed.Contains("Segoe Fluent Icons") ? "Segoe Fluent Icons" : "Segoe MDL2 Assets", size, FontStyle.Regular);

    public static Font Mono(float size) => Get(mono, size, FontStyle.Regular);

    public static Color Lift(Color color, int amount) => Color.FromArgb(color.A, Clamp(color.R + amount), Clamp(color.G + amount), Clamp(color.B + amount));

    public static Color Darken(Color color, int amount) => Color.FromArgb(color.A, Clamp(color.R - amount), Clamp(color.G - amount), Clamp(color.B - amount));

    public static Color Mix(Color from, Color to, float amount)
    {
        return Color.FromArgb(
            (int)(from.R + (to.R - from.R) * amount),
            (int)(from.G + (to.G - from.G) * amount),
            (int)(from.B + (to.B - from.B) * amount));
    }

    public static Color Alpha(Color color, int alpha) => Color.FromArgb(alpha, color.R, color.G, color.B);

    static Font Get(string family, float size, FontStyle style)
    {
        var key = family + "|" + size.ToString("0.00", CultureInfo.InvariantCulture) + "|" + style;
        if (fonts.TryGetValue(key, out var font)) return font;
        font = new Font(family, size, style, GraphicsUnit.Point);
        fonts[key] = font;
        return font;
    }

    static HashSet<string> Installed()
    {
        try
        {
            using var collection = new InstalledFontCollection();
            return collection.Families.Select(family => family.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        }
        catch
        {
            return new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        }
    }

    static int Clamp(int value) => Math.Clamp(value, 0, 255);
}
