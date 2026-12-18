using System.Drawing;
using System.Runtime.InteropServices;

namespace ProjectBrain.Desktop.Ui.Theming;

public enum ThemeMode
{
    Dark,
    Light
}

/// <summary>
/// Semantic color tokens matching the AxiomNode Project Brain desktop design system
/// (obsidian carbon surfaces, signal coral #ef493f accent, warm alabaster #e8e5dc highlight).
/// </summary>
public sealed record ThemePalette(
    ThemeMode Mode,
    Color Canvas,
    Color Rail,
    Color Header,
    Color Surface,
    Color SurfaceElevated,
    Color SurfaceHover,
    Color InputBack,
    Color Border,
    Color BorderStrong,
    Color TextPrimary,
    Color TextSecondary,
    Color TextMuted,
    Color Accent,
    Color AccentHover,
    Color AccentSoft,
    Color AccentBorder,
    Color Highlight,
    Color HighlightHover,
    Color HighlightForeground,
    Color AiAccent,
    Color AiHover,
    Color AiSoft,
    Color Success,
    Color SuccessHover,
    Color SuccessSoft,
    Color Warning,
    Color WarningSoft,
    Color Danger,
    Color DangerHover,
    Color DangerSoft,
    Color Info,
    Color InfoSoft,
    Color NavText,
    Color NavTextActive,
    Color NavHover,
    Color NavActiveBack,
    Color GridHeaderBack,
    Color GridAltRow,
    Color GridSelectionBack,
    Color BrandGradientStart,
    Color BrandGradientEnd)
{
    /// <summary>AxiomNode Project Brain signature obsidian + coral + alabaster dark theme.</summary>
    public static ThemePalette Dark { get; } = new(
        Mode: ThemeMode.Dark,
        Canvas: Color.FromArgb(0x09, 0x0A, 0x09),           // --pb-app-bg
        Rail: Color.FromArgb(0x0D, 0x0E, 0x0C),             // --pb-shell
        Header: Color.FromArgb(0x0D, 0x0E, 0x0C),           // --pb-shell
        Surface: Color.FromArgb(0x15, 0x16, 0x14),          // --pb-panel
        SurfaceElevated: Color.FromArgb(0x19, 0x1A, 0x18),  // --pb-surface-2
        SurfaceHover: Color.FromArgb(0x22, 0x23, 0x20),     // hover control
        InputBack: Color.FromArgb(0x11, 0x12, 0x10),        // --pb-surface
        Border: Color.FromArgb(0x29, 0x2A, 0x27),           // --border
        BorderStrong: Color.FromArgb(0x3A, 0x3B, 0x37),
        TextPrimary: Color.FromArgb(0xF0, 0xED, 0xE4),      // --pb-text-strong
        TextSecondary: Color.FromArgb(0xAA, 0xA7, 0x9E),    // --pb-text-secondary
        TextMuted: Color.FromArgb(0x6F, 0x70, 0x6A),        // --pb-text-muted
        Accent: Color.FromArgb(0xEF, 0x49, 0x3F),           // --pb-accent (#ef493f)
        AccentHover: Color.FromArgb(0xDC, 0x3B, 0x32),
        AccentSoft: Color.FromArgb(0x26, 0x14, 0x12),       // rgba(239,73,63,0.11) on dark
        AccentBorder: Color.FromArgb(0x5C, 0x26, 0x22),
        Highlight: Color.FromArgb(0xE8, 0xE5, 0xDC),        // --pb-highlight (#e8e5dc)
        HighlightHover: Color.FromArgb(0xF5, 0xF2, 0xEA),
        HighlightForeground: Color.FromArgb(0x09, 0x0A, 0x09),
        AiAccent: Color.FromArgb(0xEF, 0x49, 0x3F),         // Coral focal AI accent
        AiHover: Color.FromArgb(0xDC, 0x3B, 0x32),
        AiSoft: Color.FromArgb(0x26, 0x14, 0x12),
        Success: Color.FromArgb(0x22, 0xC5, 0x5E),          // --pb-success
        SuccessHover: Color.FromArgb(0x16, 0xA3, 0x4A),
        SuccessSoft: Color.FromArgb(0x10, 0x24, 0x17),
        Warning: Color.FromArgb(0xD9, 0xA4, 0x41),          // --pb-warning
        WarningSoft: Color.FromArgb(0x29, 0x21, 0x11),
        Danger: Color.FromArgb(0xEF, 0x49, 0x3F),           // --pb-danger
        DangerHover: Color.FromArgb(0xC8, 0x33, 0x2B),
        DangerSoft: Color.FromArgb(0x2A, 0x14, 0x13),
        Info: Color.FromArgb(0x38, 0xBD, 0xF8),             // --pb-info
        InfoSoft: Color.FromArgb(0x10, 0x23, 0x2D),
        NavText: Color.FromArgb(0x6F, 0x70, 0x6A),
        NavTextActive: Color.FromArgb(0xF0, 0xED, 0xE4),
        NavHover: Color.FromArgb(0x15, 0x16, 0x14),
        NavActiveBack: Color.FromArgb(0x15, 0x16, 0x14),
        GridHeaderBack: Color.FromArgb(0x19, 0x1A, 0x18),
        GridAltRow: Color.FromArgb(0x12, 0x13, 0x11),
        GridSelectionBack: Color.FromArgb(0x26, 0x17, 0x15),
        BrandGradientStart: Color.FromArgb(0xEF, 0x49, 0x3F),
        BrandGradientEnd: Color.FromArgb(0xD9, 0x3A, 0x31));

    /// <summary>AxiomNode Project Brain daylight theme (:root[data-theme='light']).</summary>
    public static ThemePalette Light { get; } = new(
        Mode: ThemeMode.Light,
        Canvas: Color.FromArgb(0xEE, 0xF3, 0xF9),           // --pb-app-bg
        Rail: Color.FromArgb(0xF7, 0xF9, 0xFC),             // --pb-shell
        Header: Color.FromArgb(0xF7, 0xF9, 0xFC),           // --pb-shell
        Surface: Color.FromArgb(0xFF, 0xFF, 0xFF),          // --pb-panel
        SurfaceElevated: Color.FromArgb(0xF3, 0xF6, 0xFA),  // --pb-surface-2
        SurfaceHover: Color.FromArgb(0xE8, 0xEE, 0xF7),
        InputBack: Color.FromArgb(0xFF, 0xFF, 0xFF),
        Border: Color.FromArgb(0xD7, 0xE0, 0xEB),
        BorderStrong: Color.FromArgb(0xB8, 0xC6, 0xD8),
        TextPrimary: Color.FromArgb(0x0F, 0x17, 0x2A),      // --pb-text-strong
        TextSecondary: Color.FromArgb(0x47, 0x55, 0x69),    // --pb-text-secondary
        TextMuted: Color.FromArgb(0x64, 0x74, 0x8B),        // --pb-text-muted
        Accent: Color.FromArgb(0xEF, 0x49, 0x3F),           // --pb-accent
        AccentHover: Color.FromArgb(0xD6, 0x39, 0x30),
        AccentSoft: Color.FromArgb(0xFD, 0xEC, 0xEB),
        AccentBorder: Color.FromArgb(0xF6, 0xB8, 0xB4),
        Highlight: Color.FromArgb(0x17, 0x20, 0x33),
        HighlightHover: Color.FromArgb(0x0F, 0x17, 0x2A),
        HighlightForeground: Color.White,
        AiAccent: Color.FromArgb(0xEF, 0x49, 0x3F),
        AiHover: Color.FromArgb(0xD6, 0x39, 0x30),
        AiSoft: Color.FromArgb(0xFD, 0xEC, 0xEB),
        Success: Color.FromArgb(0x15, 0x80, 0x3D),
        SuccessHover: Color.FromArgb(0x16, 0x65, 0x34),
        SuccessSoft: Color.FromArgb(0xEC, 0xFD, 0xF5),
        Warning: Color.FromArgb(0xA1, 0x62, 0x07),
        WarningSoft: Color.FromArgb(0xFE, 0xF9, 0xC3),
        Danger: Color.FromArgb(0xB9, 0x1C, 0x1C),
        DangerHover: Color.FromArgb(0x99, 0x1B, 0x1B),
        DangerSoft: Color.FromArgb(0xFE, 0xF2, 0xF2),
        Info: Color.FromArgb(0x03, 0x69, 0xA1),
        InfoSoft: Color.FromArgb(0xF0, 0xF9, 0xFF),
        NavText: Color.FromArgb(0x64, 0x74, 0x8B),
        NavTextActive: Color.FromArgb(0x0F, 0x17, 0x2A),
        NavHover: Color.FromArgb(0xEE, 0xF3, 0xF9),
        NavActiveBack: Color.FromArgb(0xFF, 0xFF, 0xFF),
        GridHeaderBack: Color.FromArgb(0xF3, 0xF6, 0xFA),
        GridAltRow: Color.FromArgb(0xF8, 0xFA, 0xFC),
        GridSelectionBack: Color.FromArgb(0xFD, 0xEC, 0xEB),
        BrandGradientStart: Color.FromArgb(0xEF, 0x49, 0x3F),
        BrandGradientEnd: Color.FromArgb(0xDC, 0x3B, 0x32));

    /// <summary>Accessible Windows High Contrast fallback.</summary>
    public static ThemePalette HighContrast { get; } = new(
        Mode: ThemeMode.Light,
        Canvas: SystemColors.Window,
        Rail: SystemColors.Window,
        Header: SystemColors.Window,
        Surface: SystemColors.Window,
        SurfaceElevated: SystemColors.Window,
        SurfaceHover: SystemColors.Highlight,
        InputBack: SystemColors.Window,
        Border: SystemColors.WindowText,
        BorderStrong: SystemColors.WindowText,
        TextPrimary: SystemColors.WindowText,
        TextSecondary: SystemColors.WindowText,
        TextMuted: SystemColors.WindowText,
        Accent: SystemColors.Highlight,
        AccentHover: SystemColors.Highlight,
        AccentSoft: SystemColors.Window,
        AccentBorder: SystemColors.Highlight,
        Highlight: SystemColors.Highlight,
        HighlightHover: SystemColors.Highlight,
        HighlightForeground: SystemColors.HighlightText,
        AiAccent: SystemColors.Highlight,
        AiHover: SystemColors.Highlight,
        AiSoft: SystemColors.Window,
        Success: SystemColors.Highlight,
        SuccessHover: SystemColors.Highlight,
        SuccessSoft: SystemColors.Window,
        Warning: SystemColors.Highlight,
        WarningSoft: SystemColors.Window,
        Danger: SystemColors.Highlight,
        DangerHover: SystemColors.Highlight,
        DangerSoft: SystemColors.Window,
        Info: SystemColors.Highlight,
        InfoSoft: SystemColors.Window,
        NavText: SystemColors.WindowText,
        NavTextActive: SystemColors.HighlightText,
        NavHover: SystemColors.Highlight,
        NavActiveBack: SystemColors.Highlight,
        GridHeaderBack: SystemColors.Window,
        GridAltRow: SystemColors.Window,
        GridSelectionBack: SystemColors.Highlight,
        BrandGradientStart: SystemColors.Highlight,
        BrandGradientEnd: SystemColors.Highlight);
}

internal static class NativeWindowChrome
{
    private const int DwmwaUseImmersiveDarkMode = 20;
    private const int DwmwaUseImmersiveDarkModeBefore20H1 = 19;

    [DllImport("dwmapi.dll", PreserveSig = true)]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

    [DllImport("uxtheme.dll", CharSet = CharSet.Unicode, PreserveSig = true)]
    private static extern int SetWindowTheme(IntPtr hwnd, string? pszSubAppName, string? pszSubIdList);

    public static void ApplyTitleBar(Form form, ThemeMode mode)
    {
        if (SystemInformation.HighContrast || form.IsDisposed || !form.IsHandleCreated) return;
        try
        {
            var dark = mode == ThemeMode.Dark ? 1 : 0;
            if (DwmSetWindowAttribute(form.Handle, DwmwaUseImmersiveDarkMode, ref dark, sizeof(int)) != 0)
                _ = DwmSetWindowAttribute(form.Handle, DwmwaUseImmersiveDarkModeBefore20H1, ref dark, sizeof(int));
        }
        catch (Exception)
        {
            // Older Windows builds without DWM dark mode attribute ignore safely.
        }
    }

    public static void ApplyDarkScrollbars(Control control, ThemeMode mode)
    {
        if (SystemInformation.HighContrast || control.IsDisposed) return;
        void Apply()
        {
            if (control.IsDisposed || !control.IsHandleCreated) return;
            try
            {
                _ = SetWindowTheme(control.Handle, mode == ThemeMode.Dark ? "DarkMode_Explorer" : "Explorer", null);
            }
            catch (Exception)
            {
                // Ignore on platforms where DarkMode_Explorer is unavailable.
            }
        }

        if (control.IsHandleCreated) Apply();
        else control.HandleCreated += (_, _) => Apply();
    }
}
