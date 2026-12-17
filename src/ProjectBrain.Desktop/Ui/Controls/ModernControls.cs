using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using ProjectBrain.Desktop.Ui.Theming;

namespace ProjectBrain.Desktop.Ui.Controls;

/// <summary>Double-buffered card container with antialiased rounded corners, subtle border, and optional accent stripe.</summary>
internal class RoundedPanel : Panel
{
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int CornerRadius { get; set; } = 12;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color FillColor { get; set; } = UiTheme.Current.Surface;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color BorderColor { get; set; } = UiTheme.Current.Border;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color? AccentStripeColor { get; set; }
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int BorderThickness { get; set; } = 1;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool DashedBorder { get; set; }

    public RoundedPanel()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = UiTheme.Current.Surface;
        Padding = new Padding(16);
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        e.Graphics.Clear(UiTheme.ResolveBackColor(Parent, UiTheme.Current.Canvas));
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(UiTheme.ResolveBackColor(Parent, UiTheme.Current.Canvas));
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;

        var bounds = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        if (bounds.Width <= 2 || bounds.Height <= 2) return;

        using var path = VectorIcons.RoundedRect(bounds, CornerRadius);
        using (var fill = new SolidBrush(FillColor))
            g.FillPath(fill, path);

        if (AccentStripeColor is { } stripe)
        {
            var clipState = g.Save();
            g.SetClip(path);
            using var stripeBrush = new SolidBrush(stripe);
            g.FillRectangle(stripeBrush, 0, 0, 4, Height);
            g.Restore(clipState);
        }

        if (BorderThickness > 0)
        {
            using var pen = new Pen(BorderColor, BorderThickness);
            if (DashedBorder) pen.DashStyle = DashStyle.Dash;
            g.DrawPath(pen, path);
        }
    }
}

/// <summary>
/// Modern rounded WinForms Button subclass with crisp vector icons, semantic variants,
/// smooth hover/press feedback, and full keyboard/automation compatibility.
/// </summary>
internal sealed class ModernButton : Button
{
    private bool hovered;
    private bool pressed;
    private string? iconName;
    private ButtonVariant variant = ButtonVariant.Secondary;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int CornerRadius { get; set; } = 8;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool Compact { get; set; }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public ButtonVariant Variant
    {
        get => variant;
        set
        {
            variant = value;
            SyncIconAndColors();
            Invalidate();
        }
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string? IconName
    {
        get => iconName;
        set
        {
            iconName = value;
            SyncIconAndColors();
            Invalidate();
        }
    }

    public ModernButton()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        UseMnemonic = false;
        UseVisualStyleBackColor = false;
        Cursor = Cursors.Hand;
        Font = UiTheme.Body(9.5f, FontStyle.Bold);
        Margin = new Padding(0, 0, 8, 8);
        Padding = new Padding(12, 0, 12, 0);
        MinimumSize = new Size(44, 36);
        AutoSize = true;
        SyncIconAndColors();
    }

    public void RefreshTheme()
    {
        SyncIconAndColors();
        Invalidate();
    }

    private void SyncIconAndColors()
    {
        var (_, fg, _) = ResolvePalette(false, false);
        ForeColor = fg;
        Image = string.IsNullOrEmpty(iconName) ? null : VectorIcons.Render(iconName, fg, Compact ? 14 : 15);
    }

    public override Size GetPreferredSize(Size proposedSize)
    {
        var flags = TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix;
        var textSize = string.IsNullOrEmpty(Text) ? Size.Empty : TextRenderer.MeasureText(Text, Font, new Size(int.MaxValue, int.MaxValue), flags);
        var hasIcon = !string.IsNullOrEmpty(iconName);
        var iconWidth = hasIcon ? (Compact ? 14 : 15) : 0;
        var gap = hasIcon && !string.IsNullOrEmpty(Text) ? 8 : 0;
        var padH = Compact ? 24 : 30;
        var width = Math.Max(MinimumSize.Width, textSize.Width + iconWidth + gap + padH);
        var height = Math.Max(MinimumSize.Height, textSize.Height + (Compact ? 14 : 18));
        return new Size(width, height);
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        hovered = true;
        Invalidate();
        base.OnMouseEnter(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        hovered = false;
        pressed = false;
        Invalidate();
        base.OnMouseLeave(e);
    }

    protected override void OnMouseDown(MouseEventArgs mevent)
    {
        if (mevent.Button == MouseButtons.Left) { pressed = true; Invalidate(); }
        base.OnMouseDown(mevent);
    }

    protected override void OnMouseUp(MouseEventArgs mevent)
    {
        pressed = false;
        Invalidate();
        base.OnMouseUp(mevent);
    }

    protected override void OnEnabledChanged(EventArgs e)
    {
        Cursor = Enabled ? Cursors.Hand : Cursors.Default;
        Invalidate();
        base.OnEnabledChanged(e);
    }

    protected override void OnPaintBackground(PaintEventArgs pevent)
    {
        pevent.Graphics.Clear(UiTheme.ResolveBackColor(Parent, UiTheme.Current.Canvas));
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(UiTheme.ResolveBackColor(Parent, UiTheme.Current.Canvas));
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

        var (bg, fg, border) = ResolvePalette(hovered && Enabled, pressed && Enabled);
        var rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        if (rect.Width <= 2 || rect.Height <= 2) return;

        using var path = VectorIcons.RoundedRect(rect, CornerRadius);
        using (var brush = new SolidBrush(bg))
            g.FillPath(brush, path);

        if (border.A > 0)
        {
            using var pen = new Pen(Focused ? UiTheme.Current.Accent : border, Focused ? 1.5f : 1f);
            g.DrawPath(pen, path);
        }

        var hasIcon = !string.IsNullOrEmpty(iconName);
        var iconSize = Compact ? 14 : 15;
        var hasText = !string.IsNullOrEmpty(Text);
        var textFlags = TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis;
        var textSize = hasText ? TextRenderer.MeasureText(g, Text, Font, new Size(Math.Max(10, Width - 16), Height), textFlags) : Size.Empty;
        var gap = hasIcon && hasText ? 7 : 0;
        var totalWidth = (hasIcon ? iconSize : 0) + gap + textSize.Width;
        var startX = Math.Max(8, (Width - totalWidth) / 2);

        if (hasIcon)
        {
            var iconImg = VectorIcons.Render(iconName!, fg, iconSize);
            var iconY = (Height - iconSize) / 2;
            g.DrawImage(iconImg, startX, iconY, iconSize, iconSize);
            startX += iconSize + gap;
        }

        if (hasText)
        {
            var textRect = new Rectangle(startX, 0, Math.Max(10, Width - startX - 6), Height);
            TextRenderer.DrawText(g, Text, Font, textRect, fg, textFlags | TextFormatFlags.VerticalCenter);
        }
    }

    private (Color Bg, Color Fg, Color Border) ResolvePalette(bool isHover, bool isPress)
    {
        var p = UiTheme.Current;
        if (!Enabled)
            return (p.SurfaceElevated, p.TextMuted, p.Border);

        return variant switch
        {
            ButtonVariant.Primary => (
                isPress ? ControlPaint.Dark(p.Highlight, 0.06f) : isHover ? p.HighlightHover : p.Highlight,
                p.HighlightForeground,
                p.Highlight),
            ButtonVariant.Ai => (
                isPress ? ControlPaint.Dark(p.AccentHover, 0.08f) : isHover ? p.AccentHover : p.Accent,
                p.Mode == ThemeMode.Dark ? Color.FromArgb(0x09, 0x0A, 0x09) : Color.White,
                p.Accent),
            ButtonVariant.Success => (
                isPress ? ControlPaint.Dark(p.SuccessHover, 0.08f) : isHover ? p.SuccessHover : p.Success,
                p.Mode == ThemeMode.Dark ? Color.FromArgb(0x09, 0x0A, 0x09) : Color.White,
                p.Success),
            ButtonVariant.Danger => (
                isPress ? ControlPaint.Dark(p.DangerHover, 0.08f) : isHover ? p.DangerHover : p.Danger,
                Color.White,
                p.Danger),
            ButtonVariant.Ghost => (
                isHover ? p.SurfaceHover : Color.Transparent,
                isHover ? p.TextPrimary : p.TextSecondary,
                isHover ? p.Border : Color.Transparent),
            _ => (
                isPress ? p.SurfaceHover : isHover ? p.SurfaceHover : p.SurfaceElevated,
                p.TextPrimary,
                isHover ? p.BorderStrong : p.Border)
        };
    }
}

/// <summary>
/// Horizontal uppercase monospace workspace navigation tab matching AxiomNode Project Brain's WorkspaceNav
/// with coral active icon, panel pill background, and 2px coral bottom indicator bar.
/// </summary>
internal sealed class ModernNavButton : Button
{
    private bool hovered;
    private bool active;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string IconName { get; set; } = "Overview";

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool Active
    {
        get => active;
        set
        {
            if (active == value && Image is not null) return;
            active = value;
            SyncState();
            Invalidate();
        }
    }

    public ModernNavButton(string label, string iconName, string accessibleName)
    {
        IconName = iconName;
        Text = label;
        AccessibleName = accessibleName;
        UseMnemonic = false;
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        Cursor = Cursors.Hand;
        Height = 36;
        Margin = new Padding(0, 4, 4, 0);
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        SyncState();
        UpdateWidth();
    }

    public void RefreshTheme()
    {
        SyncState();
        UpdateWidth();
        Invalidate();
    }

    private void UpdateWidth()
    {
        var display = Text.ToUpperInvariant();
        var measured = TextRenderer.MeasureText(display, Font, new Size(int.MaxValue, 32), TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
        Width = Math.Max(74, measured.Width + 38);
    }

    private void SyncState()
    {
        var p = UiTheme.Current;
        ForeColor = active ? p.NavTextActive : p.NavText;
        BackColor = active ? p.NavActiveBack : p.Rail;
        Font = UiTheme.Mono(8.2f, active ? FontStyle.Bold : FontStyle.Regular);
        Image = VectorIcons.Render(IconName, active ? p.Accent : p.NavText, 14);
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        hovered = true;
        Invalidate();
        base.OnMouseEnter(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        hovered = false;
        Invalidate();
        base.OnMouseLeave(e);
    }

    protected override void OnPaintBackground(PaintEventArgs pevent)
    {
        pevent.Graphics.Clear(UiTheme.Current.Header);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        var p = UiTheme.Current;
        g.Clear(p.Header);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

        var pillRect = new RectangleF(0.5f, 2f, Width - 1.5f, Height - 7f);
        if (active || hovered)
        {
            using var path = VectorIcons.RoundedRect(pillRect, 6f);
            using var brush = new SolidBrush(active ? p.NavActiveBack : p.NavHover);
            g.FillPath(brush, path);
            if (active)
            {
                using var borderPen = new Pen(p.Border, 1f);
                g.DrawPath(borderPen, path);
            }
        }

        if (active)
        {
            using var accentBrush = new SolidBrush(p.Accent);
            using var barPath = VectorIcons.RoundedRect(new RectangleF(10f, Height - 3f, Width - 20f, 2.5f), 1.5f);
            g.FillPath(accentBrush, barPath);
        }

        var iconColor = active ? p.Accent : hovered ? p.TextSecondary : p.NavText;
        var textColor = active ? p.NavTextActive : hovered ? p.TextSecondary : p.NavText;
        var iconImg = VectorIcons.Render(IconName, iconColor, 14);
        var centerY = (int)((pillRect.Top + pillRect.Bottom) / 2f);
        g.DrawImage(iconImg, 10, centerY - 7, 14, 14);

        var textRect = new Rectangle(29, (int)pillRect.Top, Width - 35, (int)pillRect.Height);
        TextRenderer.DrawText(g, Text.ToUpperInvariant(), Font, textRect, textColor,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
    }
}

/// <summary>Antialiased rounded pill badge with optional glowing status dot.</summary>
internal sealed class ModernBadge : Label
{
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color PillFill { get; set; }
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color PillBorder { get; set; }
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color PillText { get; set; }
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool ShowDot { get; set; }

    public ModernBadge(string text, Color foreground, Color background, bool showDot = false)
    {
        Text = text;
        AccessibleName = text;
        PillText = foreground;
        PillFill = background;
        PillBorder = Color.FromArgb(95, foreground);
        ShowDot = showDot;
        AutoSize = false;
        Font = UiTheme.Body(8.5f, FontStyle.Bold);
        Margin = new Padding(0, 0, 6, 4);
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        UpdateMeasuredSize();
    }

    protected override void OnTextChanged(EventArgs e)
    {
        base.OnTextChanged(e);
        UpdateMeasuredSize();
        Invalidate();
    }

    private void UpdateMeasuredSize()
    {
        var measured = TextRenderer.MeasureText(Text, Font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
        Size = new Size(measured.Width + (ShowDot ? 28 : 18), 24);
    }

    protected override void OnPaintBackground(PaintEventArgs pevent)
    {
        pevent.Graphics.Clear(UiTheme.ResolveBackColor(Parent, UiTheme.Current.Surface));
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(UiTheme.ResolveBackColor(Parent, UiTheme.Current.Surface));
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

        var rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        using var path = VectorIcons.RoundedRect(rect, Height / 2f);
        using (var brush = new SolidBrush(PillFill))
            g.FillPath(brush, path);
        using (var pen = new Pen(PillBorder, 1f))
            g.DrawPath(pen, path);

        var textX = 9;
        if (ShowDot)
        {
            using var dotBrush = new SolidBrush(PillText);
            g.FillEllipse(dotBrush, 9, (Height - 6) / 2f, 6, 6);
            textX = 20;
        }

        var textRect = new Rectangle(textX, 0, Width - textX - 6, Height);
        TextRenderer.DrawText(g, Text, Font, textRect, PillText,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
    }
}

/// <summary>Smooth rounded progress bar with gradient fill.</summary>
internal sealed class ModernProgressBar : Control
{
    private int progressValue;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int Value
    {
        get => progressValue;
        set
        {
            progressValue = Math.Clamp(value, 0, 100);
            Invalidate();
        }
    }

    public ModernProgressBar()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Height = 10;
        MinimumSize = new Size(80, 10);
        AccessibleName = "Progress";
    }

    protected override void OnPaintBackground(PaintEventArgs pevent)
    {
        pevent.Graphics.Clear(UiTheme.ResolveBackColor(Parent, UiTheme.Current.Surface));
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(UiTheme.ResolveBackColor(Parent, UiTheme.Current.Surface));
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;

        var p = UiTheme.Current;
        var trackRect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        using var trackPath = VectorIcons.RoundedRect(trackRect, Height / 2f);
        using (var trackBrush = new SolidBrush(p.InputBack))
            g.FillPath(trackBrush, trackPath);
        using (var trackBorder = new Pen(p.Border, 1f))
            g.DrawPath(trackBorder, trackPath);

        if (progressValue <= 0) return;
        var fillW = Math.Max(Height, (Width - 2f) * (progressValue / 100f));
        var fillRect = new RectangleF(1f, 1f, Math.Min(Width - 2f, fillW), Height - 2f);
        using var fillPath = VectorIcons.RoundedRect(fillRect, Height / 2f);
        using var grad = new LinearGradientBrush(fillRect, p.Accent, p.Success, 0f);
        g.FillPath(grad, fillPath);
    }
}

/// <summary>Rounded focus-ring wrapper around a native TextBox (with optional leading icon).</summary>
internal sealed class ModernInputFrame : Panel
{
    private readonly TextBox inner;
    private readonly string? iconName;
    private bool focused;

    public ModernInputFrame(TextBox textBox, string? leadingIcon = null)
    {
        inner = textBox;
        iconName = leadingIcon;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);

        inner.BorderStyle = BorderStyle.None;
        inner.BackColor = UiTheme.Current.InputBack;
        inner.ForeColor = UiTheme.Current.TextPrimary;
        inner.Font = UiTheme.Body(9.5f);

        Padding = inner.Multiline
            ? new Padding(12, 10, 12, 10)
            : new Padding(leadingIcon is null ? 12 : 34, 8, 12, 6);
        Height = inner.Multiline ? Math.Max(96, inner.Height + 16) : 36;
        Width = Math.Max(140, inner.Width);
        Margin = new Padding(0, 0, 8, 8);

        inner.Dock = DockStyle.Fill;
        NativeWindowChrome.ApplyDarkScrollbars(inner, UiTheme.Current.Mode);
        inner.GotFocus += (_, _) => { focused = true; Invalidate(); };
        inner.LostFocus += (_, _) => { focused = false; Invalidate(); };
        Controls.Add(inner);
    }

    public void RefreshTheme()
    {
        inner.BackColor = UiTheme.Current.InputBack;
        inner.ForeColor = UiTheme.Current.TextPrimary;
        Invalidate();
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        e.Graphics.Clear(UiTheme.ResolveBackColor(Parent, UiTheme.Current.Surface));
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(UiTheme.ResolveBackColor(Parent, UiTheme.Current.Surface));
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;

        var p = UiTheme.Current;
        var rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        using var path = VectorIcons.RoundedRect(rect, 8f);
        using (var brush = new SolidBrush(p.InputBack))
            g.FillPath(brush, path);
        using (var pen = new Pen(focused ? p.Accent : p.BorderStrong, focused ? 1.5f : 1f))
            g.DrawPath(pen, path);

        if (!string.IsNullOrEmpty(iconName))
        {
            var img = VectorIcons.Render(iconName, focused ? p.Accent : p.TextMuted, 14);
            g.DrawImage(img, 11, (Height - 14) / 2, 14, 14);
        }
    }
}

/// <summary>Borderless TabControl that removes Win32's 4px white tab-frame chrome.</summary>
internal sealed class BorderlessTabControl : TabControl
{
    private const int TcmAdjustRect = 0x1328;

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    public BorderlessTabControl()
    {
        Appearance = TabAppearance.FlatButtons;
        SizeMode = TabSizeMode.Fixed;
        ItemSize = new Size(0, 1);
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == TcmAdjustRect && !DesignMode)
        {
            var rc = Marshal.PtrToStructure<NativeRect>(m.LParam);
            rc.Left -= 4;
            rc.Top -= 4;
            rc.Right += 4;
            rc.Bottom += 4;
            Marshal.StructureToPtr(rc, m.LParam, true);
            m.Result = IntPtr.Zero;
            return;
        }
        base.WndProc(ref m);
    }
}

/// <summary>Owner-drawn modern ComboBox that paints cleanly without Win32 white border or arrow button chrome.</summary>
internal sealed class ModernComboBox : ComboBox
{
    private const int WmPaint = 0x000F;
    private const int WmPrint = 0x0317;

    public ModernComboBox()
    {
        DrawMode = DrawMode.OwnerDrawFixed;
        DropDownStyle = ComboBoxStyle.DropDownList;
        FlatStyle = FlatStyle.Flat;
        ItemHeight = 22;
        Font = UiTheme.Body(9.5f);
        RefreshTheme();
    }

    public void RefreshTheme()
    {
        var p = UiTheme.Current;
        BackColor = p.InputBack;
        ForeColor = p.TextPrimary;
        NativeWindowChrome.ApplyDarkScrollbars(this, p.Mode);
        Invalidate();
    }

    protected override void WndProc(ref Message m)
    {
        base.WndProc(ref m);
        if ((m.Msg != WmPaint && m.Msg != WmPrint) || Width <= 4 || Height <= 4) return;

        using var g = m.Msg == WmPrint && m.WParam != IntPtr.Zero
            ? Graphics.FromHdc(m.WParam)
            : Graphics.FromHwnd(Handle);
        DrawModernOverlay(g);
    }

    private void DrawModernOverlay(Graphics g)
    {
        var p = UiTheme.Current;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;

        using (var borderPen = new Pen(p.InputBack, 4f))
            g.DrawRectangle(borderPen, 0, 0, Width - 1, Height - 1);

        var arrowArea = new Rectangle(Width - 24, 0, 24, Height);
        using (var bgBrush = new SolidBrush(p.InputBack))
            g.FillRectangle(bgBrush, arrowArea);

        using var chevronPen = new Pen(Focused ? p.Accent : p.TextSecondary, 1.6f)
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round,
            LineJoin = LineJoin.Round
        };
        var cx = Width - 12f;
        var cy = Height / 2f;
        g.DrawLines(chevronPen, new[]
        {
            new PointF(cx - 4f, cy - 2f),
            new PointF(cx, cy + 2.2f),
            new PointF(cx + 4f, cy - 2f)
        });
    }

    protected override void OnDrawItem(DrawItemEventArgs e)
    {
        var p = UiTheme.Current;
        var selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
        var editBox = (e.State & DrawItemState.ComboBoxEdit) == DrawItemState.ComboBoxEdit;
        var bg = editBox ? p.InputBack : selected ? p.AccentSoft : p.SurfaceElevated;
        var fg = editBox ? p.TextPrimary : selected ? p.TextPrimary : p.TextSecondary;

        using (var brush = new SolidBrush(bg))
            e.Graphics.FillRectangle(brush, e.Bounds);

        if (e.Index >= 0 && e.Index < Items.Count)
        {
            var text = GetItemText(Items[e.Index]);
            var textBounds = new Rectangle(e.Bounds.X + 4, e.Bounds.Y, Math.Max(10, e.Bounds.Width - 24), e.Bounds.Height);
            TextRenderer.DrawText(e.Graphics, text, Font, textBounds, fg,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }
    }
}

/// <summary>Rounded frame around a ComboBox to mask the harsh native Win32 border.</summary>
internal sealed class ModernComboFrame : Panel
{
    private readonly ComboBox combo;
    private bool focused;

    public ModernComboFrame(ComboBox comboBox)
    {
        combo = comboBox;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Height = 36;
        Width = Math.Max(140, combo.Width);
        Margin = new Padding(0, 0, 8, 8);
        Padding = new Padding(6, 3, 6, 3);

        combo.Dock = DockStyle.Fill;
        combo.BackColor = UiTheme.Current.InputBack;
        combo.ForeColor = UiTheme.Current.TextPrimary;
        combo.GotFocus += (_, _) => { focused = true; Invalidate(); };
        combo.LostFocus += (_, _) => { focused = false; Invalidate(); };
        Controls.Add(combo);
    }

    public void RefreshTheme()
    {
        if (combo is ModernComboBox modern) modern.RefreshTheme();
        else
        {
            combo.BackColor = UiTheme.Current.InputBack;
            combo.ForeColor = UiTheme.Current.TextPrimary;
        }
        Invalidate();
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        e.Graphics.Clear(UiTheme.ResolveBackColor(Parent, UiTheme.Current.Surface));
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(UiTheme.ResolveBackColor(Parent, UiTheme.Current.Surface));
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        var p = UiTheme.Current;
        var rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        using var path = VectorIcons.RoundedRect(rect, 8f);
        using (var brush = new SolidBrush(p.InputBack))
            g.FillPath(brush, path);
        using (var pen = new Pen(focused ? p.Accent : p.BorderStrong, focused ? 1.5f : 1f))
            g.DrawPath(pen, path);
    }
}

/// <summary>
/// Sleek custom-painted Kanban task card inheriting from Button so keyboard navigation,
/// focus, accessibility, and smoke-test Tag inspection remain 100% native.
/// </summary>
internal sealed class KanbanTaskCard : Button
{
    private bool hovered;
    private bool selected;

    public string CardTitle { get; }
    public string PriorityText { get; }
    public Color PriorityColor { get; }
    public Color PrioritySoft { get; }
    public string? DueText { get; }
    public string StatusText { get; }
    public Color AccentColor { get; }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool Selected
    {
        get => selected;
        set
        {
            selected = value;
            Invalidate();
        }
    }

    public KanbanTaskCard(
        Guid taskId,
        string title,
        string priorityText,
        Color priorityColor,
        Color prioritySoft,
        string? dueText,
        string statusText,
        Color accentColor)
    {
        Tag = taskId;
        CardTitle = title;
        PriorityText = priorityText;
        PriorityColor = priorityColor;
        PrioritySoft = prioritySoft;
        DueText = dueText;
        StatusText = statusText;
        AccentColor = accentColor;
        Text = title;
        AccessibleName = $"Open {title}, {statusText}";
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        Cursor = Cursors.Hand;
        Width = 208;
        Height = 96;
        Margin = new Padding(0, 0, 0, 8);
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        hovered = true;
        Invalidate();
        base.OnMouseEnter(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        hovered = false;
        Invalidate();
        base.OnMouseLeave(e);
    }

    protected override void OnPaintBackground(PaintEventArgs pevent)
    {
        pevent.Graphics.Clear(UiTheme.ResolveBackColor(Parent, UiTheme.Current.Surface));
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(UiTheme.ResolveBackColor(Parent, UiTheme.Current.Surface));
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

        var p = UiTheme.Current;
        var rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        using var path = VectorIcons.RoundedRect(rect, 9f);

        var fill = selected ? p.AccentSoft : hovered ? p.SurfaceHover : p.SurfaceElevated;
        using (var brush = new SolidBrush(fill))
            g.FillPath(brush, path);

        // Left subtle priority accent bar
        var state = g.Save();
        g.SetClip(path);
        using (var stripe = new SolidBrush(PriorityColor))
            g.FillRectangle(stripe, 0, 0, 3.5f, Height);
        g.Restore(state);

        using (var pen = new Pen(selected ? p.Accent : hovered ? p.BorderStrong : p.Border, selected ? 1.5f : 1f))
            g.DrawPath(pen, path);

        // Title (up to 2 lines)
        using var titleFont = UiTheme.Body(9.5f, FontStyle.Bold);
        var titleRect = new Rectangle(12, 10, Width - 22, 38);
        TextRenderer.DrawText(g, CardTitle, titleFont, titleRect, p.TextPrimary,
            TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

        // Bottom row: priority pill + optional due date + chevron
        using var pillFont = UiTheme.Body(8f, FontStyle.Bold);
        var pillText = PriorityText.ToUpperInvariant();
        var pillMeasure = TextRenderer.MeasureText(g, pillText, pillFont, new Size(120, 20), TextFormatFlags.SingleLine);
        var pillRect = new RectangleF(12, Height - 31, pillMeasure.Width + 12, 20);
        using var pillPath = VectorIcons.RoundedRect(pillRect, 5f);
        using (var pillBg = new SolidBrush(PrioritySoft))
            g.FillPath(pillBg, pillPath);
        using (var pillPen = new Pen(Color.FromArgb(90, PriorityColor), 1f))
            g.DrawPath(pillPen, pillPath);
        TextRenderer.DrawText(g, pillText, pillFont, Rectangle.Round(pillRect), PriorityColor,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

        if (!string.IsNullOrEmpty(DueText))
        {
            using var metaFont = UiTheme.Body(8f);
            var dueX = (int)pillRect.Right + 8;
            var dueRect = new Rectangle(dueX, Height - 31, Math.Max(10, Width - dueX - 24), 20);
            TextRenderer.DrawText(g, DueText, metaFont, dueRect, p.TextMuted,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }

        var chevron = VectorIcons.Render("ChevronRight", hovered || selected ? p.Accent : p.TextMuted, 13);
        g.DrawImage(chevron, Width - 21, Height - 28, 13, 13);
    }
}

/// <summary>Selectable card button for evidence references and rich list rows.</summary>
internal sealed class SelectableRowCard : Button
{
    private bool hovered;
    private bool selected;

    public string RowTitle { get; }
    public string RowSubtitle { get; }
    public string TagText { get; }
    public string IconName { get; }
    public Color AccentColor { get; }
    public Color AccentSoft { get; }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool Selected
    {
        get => selected;
        set { selected = value; Invalidate(); }
    }

    public SelectableRowCard(string title, string subtitle, string tagText, string iconName, Color accent, Color accentSoft)
    {
        RowTitle = title;
        RowSubtitle = subtitle;
        TagText = tagText;
        IconName = iconName;
        AccentColor = accent;
        AccentSoft = accentSoft;
        Text = title;
        AccessibleName = $"Select {title}";
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        Cursor = Cursors.Hand;
        Height = 68;
        Margin = new Padding(0, 0, 0, 8);
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
    }

    protected override void OnMouseEnter(EventArgs e) { hovered = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hovered = false; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnPaintBackground(PaintEventArgs pevent)
    {
        pevent.Graphics.Clear(UiTheme.ResolveBackColor(Parent, UiTheme.Current.Surface));
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(UiTheme.ResolveBackColor(Parent, UiTheme.Current.Surface));
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

        var p = UiTheme.Current;
        var rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        using var path = VectorIcons.RoundedRect(rect, 9f);
        var bg = selected ? p.AccentSoft : hovered ? p.SurfaceHover : p.SurfaceElevated;
        using (var brush = new SolidBrush(bg))
            g.FillPath(brush, path);
        using (var pen = new Pen(selected ? p.Accent : hovered ? p.BorderStrong : p.Border, selected ? 1.5f : 1f))
            g.DrawPath(pen, path);

        // Icon tile
        var iconTile = new RectangleF(12, (Height - 32) / 2f, 32, 32);
        using var tilePath = VectorIcons.RoundedRect(iconTile, 8f);
        using (var tileBrush = new SolidBrush(AccentSoft))
            g.FillPath(tileBrush, tilePath);
        var icon = VectorIcons.Render(IconName, AccentColor, 16);
        g.DrawImage(icon, 20, (Height - 16) / 2, 16, 16);

        // Tag pill on right
        using var tagFont = UiTheme.Body(8f, FontStyle.Bold);
        var tagSize = TextRenderer.MeasureText(g, TagText.ToUpperInvariant(), tagFont, new Size(120, 20), TextFormatFlags.SingleLine);
        var tagW = tagSize.Width + 14;
        var tagRect = new RectangleF(Width - tagW - 12, 14, tagW, 20);
        using var tagPath = VectorIcons.RoundedRect(tagRect, 6f);
        using (var tagBrush = new SolidBrush(AccentSoft))
            g.FillPath(tagBrush, tagPath);
        TextRenderer.DrawText(g, TagText.ToUpperInvariant(), tagFont, Rectangle.Round(tagRect), AccentColor,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

        var textW = Math.Max(40, Width - 56 - tagW - 22);
        using var titleFont = UiTheme.Body(9.5f, FontStyle.Bold);
        using var subFont = UiTheme.Body(8.5f);
        TextRenderer.DrawText(g, RowTitle, titleFont, new Rectangle(54, 12, textW, 22), p.TextPrimary,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        TextRenderer.DrawText(g, RowSubtitle, subFont, new Rectangle(54, 36, Math.Max(40, Width - 68), 20), p.TextMuted,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
    }
}

/// <summary>
/// Modern underlined tab strip paired with a borderless TabControl so pages retain native
/// WinForms TabControl semantics (including tests) without Win32 3D chrome.
/// </summary>
internal sealed class ModernSubTabs : RoundedPanel
{
    private readonly FlowLayoutPanel strip;
    private readonly List<TabHeaderButton> headers = new();

    public TabControl InnerTabs { get; }

    public ModernSubTabs()
    {
        CornerRadius = 10;
        Padding = new Padding(1);
        FillColor = UiTheme.Current.Surface;
        BorderColor = UiTheme.Current.Border;

        strip = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 44,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Padding = new Padding(12, 0, 12, 0),
            BackColor = UiTheme.Current.GridHeaderBack
        };
        strip.Paint += (_, e) =>
        {
            using var pen = new Pen(UiTheme.Current.Border, 1f);
            e.Graphics.DrawLine(pen, 0, strip.Height - 1, strip.Width, strip.Height - 1);
        };

        InnerTabs = new BorderlessTabControl
        {
            Dock = DockStyle.Fill
        };
        InnerTabs.SelectedIndexChanged += (_, _) => SyncActiveHeader();

        Controls.Add(InnerTabs);
        Controls.Add(strip);
    }

    public TabPage AddTab(string title, Control content, Padding? padding = null)
    {
        var page = new TabPage(title)
        {
            BackColor = UiTheme.Current.Surface,
            Padding = padding ?? new Padding(14)
        };
        page.Controls.Add(content);
        InnerTabs.TabPages.Add(page);

        var index = InnerTabs.TabPages.Count - 1;
        var header = new TabHeaderButton(title);
        header.Click += (_, _) => InnerTabs.SelectedIndex = index;
        headers.Add(header);
        strip.Controls.Add(header);
        SyncActiveHeader();
        return page;
    }

    public void SelectTab(int index)
    {
        if (index >= 0 && index < InnerTabs.TabPages.Count)
            InnerTabs.SelectedIndex = index;
        SyncActiveHeader();
    }

    private void SyncActiveHeader()
    {
        for (var i = 0; i < headers.Count; i++)
            headers[i].Active = i == InnerTabs.SelectedIndex;
    }

    private sealed class TabHeaderButton : Control
    {
        private bool hovered;
        private bool active;

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool Active
        {
            get => active;
            set { active = value; Invalidate(); }
        }

        public TabHeaderButton(string text)
        {
            Text = text;
            AccessibleName = text;
            Cursor = Cursors.Hand;
            Height = 43;
            Font = UiTheme.Body(9.5f, FontStyle.Bold);
            Margin = new Padding(0, 0, 4, 0);
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            var measured = TextRenderer.MeasureText(text, Font, new Size(int.MaxValue, 40), TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
            Width = measured.Width + 24;
        }

        protected override void OnMouseEnter(EventArgs e) { hovered = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hovered = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            var p = UiTheme.Current;
            g.Clear(p.GridHeaderBack);

            var fg = active ? p.TextPrimary : hovered ? p.TextPrimary : p.TextSecondary;
            TextRenderer.DrawText(g, Text, Font, new Rectangle(0, 0, Width, Height - 2), fg,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

            if (active)
            {
                using var accent = new SolidBrush(p.Accent);
                g.FillRectangle(accent, 8, Height - 3, Width - 16, 3);
            }
        }
    }
}

/// <summary>Clean borderless renderer for StatusStrip matching Dark/Light theme with right-side status pill.</summary>
internal sealed class ModernStatusStripRenderer : ToolStripProfessionalRenderer
{
    protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
    {
        using var pen = new Pen(UiTheme.Current.Border, 1f);
        e.Graphics.DrawLine(pen, 0, 0, e.ToolStrip.Width, 0);
    }

    protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
    {
        var g = e.Graphics;
        var p = UiTheme.Current;
        using (var brush = new SolidBrush(p.Header))
            g.FillRectangle(brush, e.AffectedBounds);

        const string badgeText = "Local SQLite  ·  Private & offline";
        using var font = UiTheme.Caption(8.2f, FontStyle.Bold);
        var measured = TextRenderer.MeasureText(g, badgeText, font, new Size(400, 24), TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
        var textX = e.ToolStrip.Width - measured.Width - 18;
        if (textX > 180)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var dotY = (e.ToolStrip.Height - 6) / 2f;
            using (var glow = new SolidBrush(Color.FromArgb(55, p.Success)))
                g.FillEllipse(glow, textX - 15, dotY - 2, 10, 10);
            using (var dot = new SolidBrush(p.Success))
                g.FillEllipse(dot, textX - 13, dotY, 6, 6);
            TextRenderer.DrawText(g, badgeText, font,
                new Rectangle(textX, 0, measured.Width + 6, e.ToolStrip.Height),
                p.Success, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        }
    }
}

/// <summary>Default WinForms implementation of <see cref="IUiControlFactory"/> using custom-painted modern controls.</summary>
internal sealed class ModernWinFormsControlFactory : IUiControlFactory
{
    public Panel CreateCard(Padding? padding = null, Color? accentStripe = null, bool elevated = false) => new RoundedPanel
    {
        FillColor = elevated ? UiTheme.Current.SurfaceElevated : UiTheme.Current.Surface,
        BackColor = elevated ? UiTheme.Current.SurfaceElevated : UiTheme.Current.Surface,
        BorderColor = UiTheme.Current.Border,
        AccentStripeColor = accentStripe,
        Padding = padding ?? new Padding(16)
    };

    public Button CreateButton(string text, ButtonVariant variant = ButtonVariant.Secondary, string? iconName = null) => new ModernButton
    {
        Text = text,
        AccessibleName = text,
        Variant = variant,
        IconName = iconName
    };

    public Button CreateNavigationButton(string label, string iconName, string accessibleName) =>
        new ModernNavButton(label, iconName, accessibleName);

    public Label CreateBadge(string text, Color foreground, Color background, bool showDot = false) =>
        new ModernBadge(text, foreground, background, showDot);

    public DataGridView CreateDataGrid()
    {
        var p = UiTheme.Current;
        var grid = new DataGridView
        {
            Dock = DockStyle.Fill,
            ReadOnly = true,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AllowUserToResizeRows = false,
            MultiSelect = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            BackgroundColor = p.Surface,
            BorderStyle = BorderStyle.None,
            CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
            ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None,
            GridColor = p.Border,
            RowHeadersVisible = false,
            EnableHeadersVisualStyles = false,
            ColumnHeadersHeight = 38,
            ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
            Font = UiTheme.Body(9.5f),
            AccessibleName = "Records"
        };
        grid.RowTemplate.Height = 40;
        grid.ColumnHeadersDefaultCellStyle.BackColor = p.GridHeaderBack;
        grid.ColumnHeadersDefaultCellStyle.ForeColor = p.TextSecondary;
        grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = p.GridHeaderBack;
        grid.ColumnHeadersDefaultCellStyle.SelectionForeColor = p.TextSecondary;
        grid.ColumnHeadersDefaultCellStyle.Font = UiTheme.Body(8.5f, FontStyle.Bold);
        grid.ColumnHeadersDefaultCellStyle.Padding = new Padding(10, 0, 10, 0);
        grid.DefaultCellStyle.BackColor = p.Surface;
        grid.DefaultCellStyle.ForeColor = p.TextPrimary;
        grid.DefaultCellStyle.SelectionBackColor = p.GridSelectionBack;
        grid.DefaultCellStyle.SelectionForeColor = p.TextPrimary;
        grid.DefaultCellStyle.Padding = new Padding(10, 4, 10, 4);
        grid.AlternatingRowsDefaultCellStyle.BackColor = p.GridAltRow;
        NativeWindowChrome.ApplyDarkScrollbars(grid, p.Mode);
        return grid;
    }

    public Control CreateProgressBar(int value) => new ModernProgressBar { Value = value };

    public Control CreateTextBoxFrame(TextBox textBox, string? leadingIcon = null) =>
        new ModernInputFrame(textBox, leadingIcon);

    public Control CreateRichTextFrame(RichTextBox richTextBox)
    {
        var frame = new RoundedPanel
        {
            FillColor = UiTheme.Current.InputBack,
            BackColor = UiTheme.Current.InputBack,
            BorderColor = UiTheme.Current.Border,
            CornerRadius = 8,
            Padding = new Padding(12, 10, 12, 10)
        };
        richTextBox.BorderStyle = BorderStyle.None;
        richTextBox.BackColor = UiTheme.Current.InputBack;
        richTextBox.ForeColor = UiTheme.Current.TextPrimary;
        richTextBox.Dock = DockStyle.Fill;
        NativeWindowChrome.ApplyDarkScrollbars(richTextBox, UiTheme.Current.Mode);
        frame.Controls.Add(richTextBox);
        return frame;
    }

    public Control CreateComboBoxFrame(ComboBox comboBox) => new ModernComboFrame(comboBox);
}
