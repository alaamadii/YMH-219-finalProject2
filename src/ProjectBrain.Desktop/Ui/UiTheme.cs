using System.Drawing;
using System.Drawing.Text;
using System.Globalization;
using ProjectBrain.Desktop.Ui.Controls;
using ProjectBrain.Desktop.Ui.Theming;

namespace ProjectBrain.Desktop.Ui;

/// <summary>
/// Centralized presentation design system bridging semantic palettes, vector iconography,
/// typography, and the DevExpress-switchable <see cref="IUiControlFactory"/>.
/// </summary>
internal static class UiTheme
{
    private static readonly InstalledFontCollection InstalledFonts = new();
    private static readonly string Family = InstalledFonts.Families.Any(font => font.Name == "Inter")
        ? "Inter" : "Segoe UI";
    private static readonly string MonoFamily = InstalledFonts.Families.Any(font => font.Name == "JetBrains Mono")
        ? "JetBrains Mono"
        : InstalledFonts.Families.Any(font => font.Name == "Cascadia Code")
            ? "Cascadia Code"
            : "Consolas";

    private static ThemeMode activeMode = ThemeMode.Dark;

    public static IUiControlFactory Controls { get; set; } = new ModernWinFormsControlFactory();

    public static ThemeMode Mode => activeMode;

    public static ThemePalette Current => SystemInformation.HighContrast
        ? ThemePalette.HighContrast
        : activeMode == ThemeMode.Dark ? ThemePalette.Dark : ThemePalette.Light;

    public static void SetTheme(ThemeMode mode)
    {
        activeMode = mode;
    }

    public static ThemeMode ToggleTheme()
    {
        activeMode = activeMode == ThemeMode.Dark ? ThemeMode.Light : ThemeMode.Dark;
        return activeMode;
    }

    // Convenience semantic color accessors
    public static Color Navy => Current.TextPrimary;
    public static Color Rail => Current.Rail;
    public static Color Header => Current.Header;
    public static Color Amber => Current.Warning;
    public static Color Accent => Current.Accent;
    public static Color AiAccent => Current.AiAccent;
    public static Color Canvas => Current.Canvas;
    public static Color Surface => Current.Surface;
    public static Color SurfaceElevated => Current.SurfaceElevated;
    public static Color InputBack => Current.InputBack;
    public static Color Muted => Current.TextSecondary;
    public static Color TextMuted => Current.TextMuted;
    public static Color Success => Current.Success;
    public static Color Danger => Current.Danger;
    public static Color Info => Current.Info;
    public static Color Border => Current.Border;
    public static Color BorderStrong => Current.BorderStrong;

    public static Font Body(float size = 9.5f, FontStyle style = FontStyle.Regular) => new(Family, size, style);
    public static Font Heading(float size = 16f) => new(Family, size, FontStyle.Bold);
    public static Font Caption(float size = 8.5f, FontStyle style = FontStyle.Regular) => new(Family, size, style);
    public static Font Mono(float size = 9.5f, FontStyle style = FontStyle.Regular) => new(MonoFamily, size, style);

    public static Image IconImage(string name, Color color, int size = 16) => VectorIcons.Render(name, color, size);
    public static Bitmap BrandEmblem(int size = 28) => VectorIcons.BrandEmblem(size);
    public static Icon AppIcon() => VectorIcons.AppIcon();

    public static string? ActionIcon(string text)
    {
        var label = text.ToLower(CultureInfo.CurrentCulture);
        if (label.Contains("ollama")) return "Ollama";
        if (label.Contains("openai")) return "Review";
        if (label.Contains("conversation")) return "Conversation";
        if (label.Contains("milestone")) return "Milestone";
        if (label.Contains("tag")) return "Tag";
        if (label.Contains("api key") || label.Contains("key")) return "Key";
        if (label.Contains("create") || label.Contains("new ") || label.Contains("add ") || label.StartsWith('+')) return "Add";
        if (label.Contains("refresh") || label.Contains("rescan")) return "Refresh";
        if (label.Contains("search")) return "Search";
        if (label.Contains("edit")) return "Edit";
        if (label.Contains("archive")) return "Archive";
        if (label.Contains("restore")) return "Restore";
        if (label.Contains("open") || label.Contains("link") || label.Contains("view")) return "Open";
        if (label.Contains("copy")) return "Copy";
        if (label.Contains("generate") || label.Contains("draft") || label.Contains("codex")) return "Prompt";
        if (label.Contains("review")) return "Review";
        if (label.Contains("save") || label.Contains("export")) return "Save";
        if (label.Contains("import") || label.Contains("choose json")) return "Import";
        if (label.Contains("backup")) return "Backup";
        if (label.Contains("verify")) return "Check";
        return null;
    }

    public static ButtonVariant InferVariant(string text, bool primary = false)
    {
        var label = text.ToLower(CultureInfo.CurrentCulture);
        if (label.Contains("ollama")) return ButtonVariant.Ai;
        if (primary) return ButtonVariant.Primary;
        if (label.Contains("remove api") || label.Contains("delete")) return ButtonVariant.Danger;
        return ButtonVariant.Secondary;
    }

    public static Panel Card(Padding? padding = null, Color? accentStripe = null, bool elevated = false) =>
        Controls.CreateCard(padding, accentStripe, elevated);

    public static Button Button(string text, bool primary = false, string? icon = null) =>
        Controls.CreateButton(text, InferVariant(text, primary), icon ?? ActionIcon(text));

    public static Button Button(string text, ButtonVariant variant, string? icon = null) =>
        Controls.CreateButton(text, variant, icon ?? ActionIcon(text));

    public static Label Badge(string text, Color background, Color? foreground = null, bool showDot = false) =>
        Controls.CreateBadge(text, foreground ?? Current.TextPrimary, background, showDot);

    public static DataGridView Grid() => Controls.CreateDataGrid();

    public static Control InputFrame(TextBox box, string? leadingIcon = null) =>
        Controls.CreateTextBoxFrame(box, leadingIcon);

    public static Control RichTextFrame(RichTextBox box) => Controls.CreateRichTextFrame(box);

    public static Control ComboFrame(ComboBox combo) => Controls.CreateComboBoxFrame(combo);

    public static void ApplyWindowChrome(Form form)
    {
        form.Icon = AppIcon();
        NativeWindowChrome.ApplyTitleBar(form, Current.Mode);
    }

    /// <summary>Formats a UTC timestamp in clean invariant-safe readable format without odd RTL/calendar glyphs.</summary>
    public static string FormatTimestamp(DateTimeOffset utc) =>
        utc.ToLocalTime().ToString("MMM dd, HH:mm", CultureInfo.InvariantCulture);

    public static string FormatDate(DateTimeOffset utc) =>
        utc.ToLocalTime().ToString("MMM dd, yyyy", CultureInfo.InvariantCulture);

    public static Color ResolveBackColor(Control? parent, Color fallback)
    {
        var current = parent;
        while (current is not null)
        {
            if (current.BackColor.A == 255) return current.BackColor;
            current = current.Parent;
        }
        return fallback;
    }
}
