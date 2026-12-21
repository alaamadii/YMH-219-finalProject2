using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using DevExpress.LookAndFeel;
using DevExpress.Utils;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using DevExpress.XtraTab;
using ProjectBrain.Desktop.Ui.Theming;

namespace ProjectBrain.Desktop.Ui.Controls;

/// <summary>
/// DevExpress <see cref="PanelControl"/> card container with antialiased rounded corners,
/// subtle semantic border, and optional left accent stripe.
/// </summary>
internal class DevExpressCardPanel : PanelControl
{
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int CornerRadius { get; set; } = 12;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color FillColor
    {
        get => Appearance.BackColor;
        set
        {
            Appearance.BackColor = value;
            Appearance.Options.UseBackColor = true;
            BackColor = value;
            Invalidate();
        }
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color BorderColor
    {
        get => Appearance.BorderColor;
        set
        {
            Appearance.BorderColor = value;
            Appearance.Options.UseBorderColor = true;
            Invalidate();
        }
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color? AccentStripeColor { get; set; }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int BorderThickness { get; set; } = 1;

    public DevExpressCardPanel()
    {
        BorderStyle = BorderStyles.NoBorder;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        FillColor = UiTheme.Current.Surface;
        BorderColor = UiTheme.Current.Border;
        Padding = new Padding(16);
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
            g.DrawPath(pen, path);
        }
    }
}

/// <summary>
/// Semantic DevExpress <see cref="SimpleButton"/> supporting Primary, Secondary, AI, Success,
/// Danger, and Ghost variants with crisp vector iconography and full keyboard/accessibility support.
/// </summary>
internal sealed class DevExpressButton : SimpleButton
{
    private string? iconName;
    private ButtonVariant variant = ButtonVariant.Secondary;
    private bool compact;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public ButtonVariant Variant
    {
        get => variant;
        set
        {
            variant = value;
            RefreshTheme();
        }
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string? IconName
    {
        get => iconName;
        set
        {
            iconName = value;
            RefreshTheme();
        }
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool Compact
    {
        get => compact;
        set
        {
            compact = value;
            MinimumSize = compact ? new Size(34, 32) : new Size(44, 36);
            RefreshTheme();
        }
    }

    public DevExpressButton()
    {
        LookAndFeel.UseDefaultLookAndFeel = false;
        LookAndFeel.Style = LookAndFeelStyle.Flat;
        ButtonStyle = BorderStyles.Simple;
        AllowFocus = true;
        Cursor = Cursors.Hand;
        AutoWidthInLayoutControl = true;
        ImageOptions.ImageToTextAlignment = ImageAlignToText.LeftCenter;
        ImageOptions.ImageToTextIndent = 7;
        Margin = new Padding(0, 0, 8, 8);
        Padding = new Padding(10, 0, 10, 0);
        MinimumSize = new Size(44, 36);
        AutoSize = true;
        RefreshTheme();
    }

    public void RefreshTheme()
    {
        var (bg, fg, border, hoverBg, pressBg) = ResolvePalette();
        Font = UiTheme.Body(compact ? 8.8f : 9.5f, FontStyle.Bold);

        Appearance.BackColor = bg;
        Appearance.ForeColor = fg;
        Appearance.BorderColor = border;
        Appearance.Font = Font;
        Appearance.TextOptions.HotkeyPrefix = HKeyPrefix.None;
        Appearance.Options.UseBackColor = true;
        Appearance.Options.UseForeColor = true;
        Appearance.Options.UseBorderColor = true;
        Appearance.Options.UseFont = true;
        Appearance.Options.UseTextOptions = true;

        AppearanceHovered.BackColor = hoverBg;
        AppearanceHovered.ForeColor = variant == ButtonVariant.Ghost ? UiTheme.Current.TextPrimary : fg;
        AppearanceHovered.BorderColor = variant == ButtonVariant.Secondary ? UiTheme.Current.BorderStrong : border;
        AppearanceHovered.Options.UseBackColor = true;
        AppearanceHovered.Options.UseForeColor = true;
        AppearanceHovered.Options.UseBorderColor = true;

        AppearancePressed.BackColor = pressBg;
        AppearancePressed.ForeColor = fg;
        AppearancePressed.BorderColor = UiTheme.Current.Accent;
        AppearancePressed.Options.UseBackColor = true;
        AppearancePressed.Options.UseForeColor = true;
        AppearancePressed.Options.UseBorderColor = true;

        AppearanceDisabled.BackColor = UiTheme.Current.SurfaceElevated;
        AppearanceDisabled.ForeColor = UiTheme.Current.TextMuted;
        AppearanceDisabled.BorderColor = UiTheme.Current.Border;
        AppearanceDisabled.Options.UseBackColor = true;
        AppearanceDisabled.Options.UseForeColor = true;
        AppearanceDisabled.Options.UseBorderColor = true;

        ImageOptions.Image = string.IsNullOrEmpty(iconName)
            ? null
            : VectorIcons.Render(iconName, Enabled ? fg : UiTheme.Current.TextMuted, compact ? 14 : 15);
        ImageOptions.ImageToTextAlignment = string.IsNullOrEmpty(Text)
            ? ImageAlignToText.None
            : ImageAlignToText.LeftCenter;
        ImageOptions.Location = string.IsNullOrEmpty(Text)
            ? ImageLocation.MiddleCenter
            : ImageLocation.MiddleLeft;

        if (AutoSize)
        {
            Size = CalculatePreferredSize();
        }

        Invalidate();
    }

    public override Size GetPreferredSize(Size proposedSize) => CalculatePreferredSize();

    private Size CalculatePreferredSize()
    {
        var flags = TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix;
        var textSize = string.IsNullOrEmpty(Text)
            ? Size.Empty
            : TextRenderer.MeasureText(Text, Font, new Size(int.MaxValue, int.MaxValue), flags);
        var hasIcon = !string.IsNullOrEmpty(iconName);
        var iconWidth = hasIcon ? (compact ? 14 : 15) : 0;
        var gap = hasIcon && !string.IsNullOrEmpty(Text) ? 8 : 0;
        var padH = string.IsNullOrEmpty(Text) ? 14 : (compact ? 24 : 30);
        var width = Math.Max(MinimumSize.Width, textSize.Width + iconWidth + gap + padH);
        var height = Math.Max(MinimumSize.Height, textSize.Height + (compact ? 14 : 18));
        return new Size(width, height);
    }

    protected override void OnTextChanged(EventArgs e)
    {
        base.OnTextChanged(e);
        if (AutoSize) Size = CalculatePreferredSize();
    }

    protected override void OnEnabledChanged(EventArgs e)
    {
        Cursor = Enabled ? Cursors.Hand : Cursors.Default;
        base.OnEnabledChanged(e);
        RefreshTheme();
    }

    private (Color Bg, Color Fg, Color Border, Color HoverBg, Color PressBg) ResolvePalette()
    {
        var p = UiTheme.Current;
        return variant switch
        {
            ButtonVariant.Primary => (
                p.Highlight,
                p.HighlightForeground,
                p.Highlight,
                p.HighlightHover,
                ControlPaint.Dark(p.Highlight, 0.06f)),
            ButtonVariant.Ai => (
                p.Accent,
                p.Mode == ThemeMode.Dark ? Color.FromArgb(0x09, 0x0A, 0x09) : Color.White,
                p.Accent,
                p.AccentHover,
                ControlPaint.Dark(p.AccentHover, 0.08f)),
            ButtonVariant.Success => (
                p.Success,
                p.Mode == ThemeMode.Dark ? Color.FromArgb(0x09, 0x0A, 0x09) : Color.White,
                p.Success,
                p.SuccessHover,
                ControlPaint.Dark(p.SuccessHover, 0.08f)),
            ButtonVariant.Danger => (
                p.Danger,
                Color.White,
                p.Danger,
                p.DangerHover,
                ControlPaint.Dark(p.DangerHover, 0.08f)),
            ButtonVariant.Ghost => (
                p.Header,
                p.TextSecondary,
                p.Header,
                p.SurfaceHover,
                p.SurfaceElevated),
            _ => (
                p.SurfaceElevated,
                p.TextPrimary,
                p.Border,
                p.SurfaceHover,
                p.SurfaceHover)
        };
    }
}

/// <summary>
/// Horizontal uppercase monospace workspace navigation tab built on DevExpress <see cref="SimpleButton"/>
/// with coral active icon, panel pill highlight, and 2.5px coral bottom indicator bar.
/// </summary>
internal sealed class DevExpressNavButton : SimpleButton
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
            if (active == value && ImageOptions.Image is not null) return;
            active = value;
            SyncState();
            Invalidate();
        }
    }

    public DevExpressNavButton(string label, string iconName, string accessibleName)
    {
        IconName = iconName;
        Text = label;
        AccessibleName = accessibleName;
        LookAndFeel.UseDefaultLookAndFeel = false;
        LookAndFeel.Style = LookAndFeelStyle.Flat;
        ButtonStyle = BorderStyles.NoBorder;
        AllowFocus = true;
        Cursor = Cursors.Hand;
        Height = 36;
        Margin = Padding.Empty;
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
        BackColor = active ? p.NavActiveBack : p.Header;
        Font = UiTheme.Body(9.25f, active ? FontStyle.Bold : FontStyle.Regular);
        ImageOptions.Image = VectorIcons.Render(IconName, active ? p.Accent : p.NavText, 14);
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
            using var barPath = VectorIcons.RoundedRect(new RectangleF(1f, 6f, 3f, Height - 14f), 1.5f);
            g.FillPath(accentBrush, barPath);
        }

        var iconColor = active ? p.Accent : hovered ? p.TextSecondary : p.NavText;
        var textColor = active ? p.NavTextActive : hovered ? p.TextSecondary : p.NavText;
        var iconImg = VectorIcons.Render(IconName, iconColor, 14);
        var centerY = (int)((pillRect.Top + pillRect.Bottom) / 2f);
        g.DrawImage(iconImg, 10, centerY - 7, 14, 14);

        if (Width < LogicalToDeviceUnits(70)) return;
        var textRect = new Rectangle(34, (int)pillRect.Top, Width - 35, (int)pillRect.Height);
        TextRenderer.DrawText(g, Text, Font, textRect, textColor,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
    }
}

/// <summary>Antialiased rounded pill badge built on DevExpress <see cref="LabelControl"/>.</summary>
internal sealed class DevExpressBadge : LabelControl
{
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color PillFill { get; set; }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color PillBorder { get; set; }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color PillText { get; set; }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool ShowDot { get; set; }

    public DevExpressBadge(string text, Color foreground, Color background, bool showDot = false)
    {
        AutoSizeMode = LabelAutoSizeMode.None;
        Text = text;
        AccessibleName = text;
        PillText = foreground;
        PillFill = background;
        PillBorder = Color.FromArgb(95, foreground);
        ShowDot = showDot;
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

/// <summary>
/// Kanban task card inheriting from DevExpress <see cref="SimpleButton"/> for keyboard focus,
/// accessibility, smooth hover/selection feedback, and AxiomNode priority pill styling.
/// </summary>
internal sealed class DevExpressKanbanCard : SimpleButton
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

    public DevExpressKanbanCard(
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
        LookAndFeel.UseDefaultLookAndFeel = false;
        LookAndFeel.Style = LookAndFeelStyle.Flat;
        ButtonStyle = BorderStyles.NoBorder;
        AllowFocus = true;
        Cursor = Cursors.Hand;
        Width = 208;
        Height = 116;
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

        var state = g.Save();
        g.SetClip(path);
        using (var stripe = new SolidBrush(PriorityColor))
            g.FillRectangle(stripe, 0, 0, 3.5f, Height);
        g.Restore(state);

        using (var pen = new Pen(selected ? p.Accent : hovered ? p.BorderStrong : p.Border, selected ? 1.5f : 1f))
            g.DrawPath(pen, path);

        using var titleFont = UiTheme.Body(9.5f, FontStyle.Bold);
        var titleRect = new Rectangle(12, 10, Width - 22, 38);
        TextRenderer.DrawText(g, CardTitle, titleFont, titleRect, p.TextPrimary,
            TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

        using var pillFont = UiTheme.Body(8f, FontStyle.Bold);
        using var statusFont = UiTheme.Body(8f);
        TextRenderer.DrawText(g, StatusText, statusFont, new Rectangle(12, Height - 53, Width - 24, 18), AccentColor,
            TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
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
            var date = Width - dueX < 106 && DateTime.TryParseExact(DueText, "yyyy-MM-dd",
                System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var deadline)
                ? deadline.ToString("MMM d", System.Globalization.CultureInfo.InvariantCulture) : DueText;
            var dueRect = new Rectangle(dueX, Height - 31, Math.Max(10, Width - dueX - 24), 20);
            TextRenderer.DrawText(g, date, metaFont, dueRect, p.TextMuted,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }

        var chevron = VectorIcons.Render("ChevronRight", hovered || selected ? p.Accent : p.TextMuted, 13);
        g.DrawImage(chevron, Width - 21, Height - 28, 13, 13);
    }
}

/// <summary>Selectable card built on DevExpress <see cref="SimpleButton"/> for evidence references.</summary>
internal sealed class DevExpressSelectableRowCard : SimpleButton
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

    public DevExpressSelectableRowCard(string title, string subtitle, string tagText, string iconName, Color accent, Color accentSoft)
    {
        RowTitle = title;
        RowSubtitle = subtitle;
        TagText = tagText;
        IconName = iconName;
        AccentColor = accent;
        AccentSoft = accentSoft;
        Text = title;
        AccessibleName = $"Select {title}";
        LookAndFeel.UseDefaultLookAndFeel = false;
        LookAndFeel.Style = LookAndFeelStyle.Flat;
        ButtonStyle = BorderStyles.NoBorder;
        AllowFocus = true;
        Cursor = Cursors.Hand;
        Height = 68;
        Margin = new Padding(0, 0, 0, 8);
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
    }

    protected override void OnMouseEnter(EventArgs e) { hovered = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hovered = false; Invalidate(); base.OnMouseLeave(e); }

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

        var iconTile = new RectangleF(12, (Height - 32) / 2f, 32, 32);
        using var tilePath = VectorIcons.RoundedRect(iconTile, 8f);
        using (var tileBrush = new SolidBrush(AccentSoft))
            g.FillPath(tileBrush, tilePath);
        var icon = VectorIcons.Render(IconName, AccentColor, 16);
        g.DrawImage(icon, 20, (Height - 16) / 2, 16, 16);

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
/// Underlined tab container backed by DevExpress <see cref="XtraTabControl"/> so secondary views
/// (Workspace details, Knowledge &amp; Decisions library) use native DevExpress tab management.
/// </summary>
internal sealed class DevExpressSubTabs : DevExpressCardPanel
{
    private readonly FlowLayoutPanel strip;
    private readonly List<TabHeaderButton> headers = new();

    public XtraTabControl InnerTabs { get; }

    public DevExpressSubTabs()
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

        InnerTabs = new XtraTabControl
        {
            Dock = DockStyle.Fill,
            ShowTabHeader = DefaultBoolean.False,
            BorderStyle = BorderStyles.NoBorder,
            BorderStylePage = BorderStyles.NoBorder
        };
        InnerTabs.LookAndFeel.UseDefaultLookAndFeel = false;
        InnerTabs.LookAndFeel.Style = LookAndFeelStyle.Flat;
        InnerTabs.Appearance.BackColor = UiTheme.Current.Surface;
        InnerTabs.Appearance.Options.UseBackColor = true;
        InnerTabs.AppearancePage.PageClient.BackColor = UiTheme.Current.Surface;
        InnerTabs.AppearancePage.PageClient.Options.UseBackColor = true;
        InnerTabs.SelectedPageChanged += (_, _) => SyncActiveHeader();

        Controls.Add(InnerTabs);
        Controls.Add(strip);
    }

    public XtraTabPage AddTab(string title, Control content, Padding? padding = null)
    {
        var page = new XtraTabPage
        {
            Text = title,
            Padding = padding ?? new Padding(14)
        };
        page.Appearance.PageClient.BackColor = UiTheme.Current.Surface;
        page.Appearance.PageClient.Options.UseBackColor = true;
        page.Controls.Add(content);
        InnerTabs.TabPages.Add(page);

        var index = InnerTabs.TabPages.Count - 1;
        var header = new TabHeaderButton(title);
        header.Click += (_, _) => InnerTabs.SelectedTabPageIndex = index;
        headers.Add(header);
        strip.Controls.Add(header);
        SyncActiveHeader();
        return page;
    }

    public void SelectTab(int index)
    {
        if (index >= 0 && index < InnerTabs.TabPages.Count)
            InnerTabs.SelectedTabPageIndex = index;
        SyncActiveHeader();
    }

    private void SyncActiveHeader()
    {
        for (var i = 0; i < headers.Count; i++)
            headers[i].Active = i == InnerTabs.SelectedTabPageIndex;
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

/// <summary>
/// DevExpress <see cref="MemoEdit"/> subclass that automatically normalizes LF line endings to Windows CRLF
/// so Markdown briefs, prompts, and notes never collapse into a single unreadable line.
/// </summary>
internal sealed class DevExpressMemoEdit : MemoEdit
{
    public override string Text
    {
        get => base.Text;
        set => base.Text = UiTheme.NormalizeLineEndings(value);
    }
}

/// <summary>
/// Default DevExpress WinForms implementation of <see cref="IUiControlFactory"/> using
/// PanelControl, SimpleButton, LabelControl, GridControl/GridView, TextEdit, MemoEdit,
/// ComboBoxEdit, ProgressBarControl, MarqueeProgressBarControl, SplitContainerControl, and XtraTabControl.
/// </summary>
internal sealed class DevExpressUiControlFactory : IUiControlFactory
{
    public PanelControl CreateCard(Padding? padding = null, Color? accentStripe = null, bool elevated = false) => new DevExpressCardPanel
    {
        FillColor = elevated ? UiTheme.Current.SurfaceElevated : UiTheme.Current.Surface,
        BorderColor = UiTheme.Current.Border,
        AccentStripeColor = accentStripe,
        Padding = padding ?? new Padding(16)
    };

    public DevExpressButton CreateButton(string text, ButtonVariant variant = ButtonVariant.Secondary, string? iconName = null, bool compact = false) => new()
    {
        Text = text,
        AccessibleName = text,
        Variant = variant,
        IconName = iconName,
        Compact = compact
    };

    public DevExpressNavButton CreateNavigationButton(string label, string iconName, string accessibleName) =>
        new(label, iconName, accessibleName);

    public DevExpressBadge CreateBadge(string text, Color foreground, Color background, bool showDot = false) =>
        new(text, foreground, background, showDot);

    public GridControl CreateDataGrid()
    {
        var p = UiTheme.Current;
        var grid = new GridControl
        {
            Dock = DockStyle.Fill,
            AccessibleName = "Records"
        };
        grid.LookAndFeel.UseDefaultLookAndFeel = false;
        grid.LookAndFeel.Style = LookAndFeelStyle.Flat;

        var view = new GridView(grid)
        {
            BorderStyle = BorderStyles.NoBorder,
            FocusRectStyle = DrawFocusRectStyle.RowFullFocus,
            RowHeight = 36,
            ColumnPanelRowHeight = 34
        };

        view.OptionsBehavior.Editable = false;
        view.OptionsBehavior.ReadOnly = true;
        view.OptionsSelection.EnableAppearanceFocusedCell = false;
        view.OptionsSelection.MultiSelect = false;
        view.OptionsView.ShowGroupPanel = false;
        view.OptionsView.ShowIndicator = false;
        view.OptionsHint.ShowCellHints = true;
        view.OptionsHint.ShowColumnHeaderHints = true;
        view.OptionsView.EnableAppearanceEvenRow = true;
        view.OptionsView.ShowVerticalLines = DefaultBoolean.False;
        view.OptionsView.ShowHorizontalLines = DefaultBoolean.True;
        view.OptionsView.ColumnAutoWidth = true;
        view.OptionsCustomization.AllowQuickHideColumns = false;
        view.OptionsMenu.EnableColumnMenu = false;

        ApplyGridTheme(view, p);

        grid.MainView = view;
        grid.ViewCollection.Add(view);
        return grid;
    }

    public static void ApplyGridTheme(GridView view, ThemePalette p)
    {
        view.Appearance.HeaderPanel.BackColor = p.GridHeaderBack;
        view.Appearance.HeaderPanel.ForeColor = p.TextSecondary;
        view.Appearance.HeaderPanel.Font = UiTheme.Body(8.5f, FontStyle.Bold);
        view.Appearance.HeaderPanel.BorderColor = p.Border;
        view.Appearance.HeaderPanel.Options.UseBackColor = true;
        view.Appearance.HeaderPanel.Options.UseForeColor = true;
        view.Appearance.HeaderPanel.Options.UseFont = true;
        view.Appearance.HeaderPanel.Options.UseBorderColor = true;

        view.Appearance.Row.BackColor = p.Surface;
        view.Appearance.Row.ForeColor = p.TextPrimary;
        view.Appearance.Row.Font = UiTheme.Body(9.5f);
        view.Appearance.Row.Options.UseBackColor = true;
        view.Appearance.Row.Options.UseForeColor = true;
        view.Appearance.Row.Options.UseFont = true;

        view.Appearance.EvenRow.BackColor = p.GridAltRow;
        view.Appearance.EvenRow.ForeColor = p.TextPrimary;
        view.Appearance.EvenRow.Options.UseBackColor = true;
        view.Appearance.EvenRow.Options.UseForeColor = true;

        view.Appearance.FocusedRow.BackColor = p.GridSelectionBack;
        view.Appearance.FocusedRow.ForeColor = p.TextPrimary;
        view.Appearance.FocusedRow.Options.UseBackColor = true;
        view.Appearance.FocusedRow.Options.UseForeColor = true;

        view.Appearance.SelectedRow.BackColor = p.GridSelectionBack;
        view.Appearance.SelectedRow.ForeColor = p.TextPrimary;
        view.Appearance.SelectedRow.Options.UseBackColor = true;
        view.Appearance.SelectedRow.Options.UseForeColor = true;

        view.Appearance.HideSelectionRow.BackColor = p.GridSelectionBack;
        view.Appearance.HideSelectionRow.ForeColor = p.TextPrimary;
        view.Appearance.HideSelectionRow.Options.UseBackColor = true;
        view.Appearance.HideSelectionRow.Options.UseForeColor = true;

        view.Appearance.HorzLine.BackColor = p.Border;
        view.Appearance.HorzLine.Options.UseBackColor = true;

        view.Appearance.Empty.BackColor = p.Surface;
        view.Appearance.Empty.Options.UseBackColor = true;
    }

    public ProgressBarControl CreateProgressBar(int value)
    {
        var p = UiTheme.Current;
        var bar = new ProgressBarControl
        {
            EditValue = Math.Clamp(value, 0, 100),
            Height = 14,
            MinimumSize = new Size(80, 12),
            AccessibleName = "Progress"
        };
        bar.LookAndFeel.UseDefaultLookAndFeel = false;
        bar.LookAndFeel.Style = LookAndFeelStyle.Flat;
        bar.Properties.Minimum = 0;
        bar.Properties.Maximum = 100;
        bar.Properties.PercentView = true;
        bar.Properties.ShowTitle = false;
        bar.Properties.ProgressViewStyle = ProgressViewStyle.Solid;
        bar.Properties.BorderStyle = BorderStyles.Simple;
        bar.Properties.StartColor = p.Accent;
        bar.Properties.EndColor = p.Success;
        bar.Properties.Appearance.BackColor = p.InputBack;
        bar.Properties.Appearance.BorderColor = p.Border;
        bar.Properties.Appearance.Options.UseBackColor = true;
        bar.Properties.Appearance.Options.UseBorderColor = true;
        return bar;
    }

    public MarqueeProgressBarControl CreateMarqueeProgressBar()
    {
        var p = UiTheme.Current;
        var bar = new MarqueeProgressBarControl
        {
            Width = 220,
            Height = 10,
            AccessibleName = "Working indicator"
        };
        bar.LookAndFeel.UseDefaultLookAndFeel = false;
        bar.LookAndFeel.Style = LookAndFeelStyle.Flat;
        bar.Properties.ShowTitle = false;
        bar.Properties.ProgressAnimationMode = DevExpress.Utils.Drawing.ProgressAnimationMode.PingPong;
        bar.Properties.MarqueeAnimationSpeed = 24;
        bar.Properties.BorderStyle = BorderStyles.Simple;
        bar.Properties.StartColor = p.Accent;
        bar.Properties.EndColor = p.AccentHover;
        bar.Properties.Appearance.BackColor = p.InputBack;
        bar.Properties.Appearance.BorderColor = p.Border;
        bar.Properties.Appearance.Options.UseBackColor = true;
        bar.Properties.Appearance.Options.UseBorderColor = true;
        return bar;
    }

    public TextEdit CreateTextEdit(string? text = null, string? placeholder = null, string? leadingIcon = null, bool password = false, bool readOnly = false)
    {
        var p = UiTheme.Current;
        var edit = new TextEdit
        {
            Text = text ?? string.Empty,
            Height = 36,
            Margin = new Padding(0, 0, 8, 8)
        };
        edit.LookAndFeel.UseDefaultLookAndFeel = true;
        edit.Properties.AutoHeight = false;
        edit.Properties.BorderStyle = BorderStyles.Simple;
        edit.Properties.NullValuePrompt = placeholder ?? string.Empty;
        edit.Properties.NullValuePromptShowForEmptyValue = !string.IsNullOrEmpty(placeholder);
        edit.Properties.UseSystemPasswordChar = password;
        edit.Properties.ReadOnly = readOnly;
        edit.Properties.Padding = new Padding(8, 5, 8, 5);
        ApplyEditorTheme(edit.Properties, p, UiTheme.Body(9.5f));

        if (!string.IsNullOrEmpty(leadingIcon))
        {
            edit.Properties.ContextImageOptions.Image = VectorIcons.Render(leadingIcon, p.TextMuted, 14);
        }

        return edit;
    }

    public MemoEdit CreateMemoEdit(string? text = null, string? placeholder = null, bool readOnly = false, bool monospace = false)
    {
        var p = UiTheme.Current;
        var memo = new DevExpressMemoEdit
        {
            Text = UiTheme.NormalizeLineEndings(text),
            Margin = new Padding(0, 0, 8, 8)
        };
        memo.LookAndFeel.UseDefaultLookAndFeel = true;
        memo.Properties.ReadOnly = readOnly;
        memo.Properties.HideSelection = true;
        memo.Properties.WordWrap = true;
        memo.Properties.ScrollBars = ScrollBars.Vertical;
        memo.Properties.BorderStyle = BorderStyles.Simple;
        memo.Properties.NullValuePrompt = placeholder ?? string.Empty;
        memo.Properties.NullValuePromptShowForEmptyValue = !string.IsNullOrEmpty(placeholder);
        memo.Properties.Padding = new Padding(10, 8, 10, 8);
        ApplyEditorTheme(memo.Properties, p, monospace ? UiTheme.Mono(9.5f) : UiTheme.Body(10f));
        memo.Properties.Appearance.TextOptions.VAlignment = VertAlignment.Top;
        memo.Properties.Appearance.TextOptions.WordWrap = WordWrap.Wrap;
        memo.Properties.Appearance.Options.UseTextOptions = true;
        memo.Properties.AppearanceReadOnly.TextOptions.VAlignment = VertAlignment.Top;
        memo.Properties.AppearanceReadOnly.TextOptions.WordWrap = WordWrap.Wrap;
        memo.Properties.AppearanceReadOnly.Options.UseTextOptions = true;
        memo.HandleCreated += (_, _) =>
        {
            if (memo.MaskBox is not null)
                NativeWindowChrome.ApplyDarkScrollbars(memo.MaskBox, UiTheme.Current.Mode);
        };
        return memo;
    }

    public ComboBoxEdit CreateComboBox(string? accessibleName = null, int dropDownWidth = 0)
    {
        var p = UiTheme.Current;
        var combo = new ComboBoxEdit
        {
            Height = 36,
            Margin = new Padding(0, 0, 8, 8),
            AccessibleName = accessibleName
        };
        combo.LookAndFeel.UseDefaultLookAndFeel = true;
        combo.Properties.LookAndFeel.UseDefaultLookAndFeel = true;
        combo.Properties.AutoHeight = false;
        combo.Properties.TextEditStyle = TextEditStyles.DisableTextEditor;
        combo.Properties.BorderStyle = BorderStyles.Default;
        combo.Properties.DropDownRows = 12;
        if (dropDownWidth > 0)
            combo.Properties.PopupFormMinSize = new Size(dropDownWidth, 0);
        ApplyComboTheme(combo, p);
        return combo;
    }

    public SplitContainerControl CreateSplitContainer(bool horizontalLayout, int splitterPosition)
    {
        var p = UiTheme.Current;
        var split = new SplitContainerControl
        {
            Dock = DockStyle.Fill,
            Horizontal = horizontalLayout,
            SplitterPosition = splitterPosition,
            ShowSplitGlyph = DefaultBoolean.True,
            BorderStyle = BorderStyles.NoBorder,
            BackColor = p.Canvas
        };
        split.LookAndFeel.UseDefaultLookAndFeel = false;
        split.LookAndFeel.Style = LookAndFeelStyle.Flat;
        split.Appearance.BackColor = p.Canvas;
        split.Appearance.Options.UseBackColor = true;
        split.Panel1.Appearance.BackColor = p.Canvas;
        split.Panel1.Appearance.Options.UseBackColor = true;
        split.Panel2.Appearance.BackColor = p.Canvas;
        split.Panel2.Appearance.Options.UseBackColor = true;
        split.Panel1.Padding = horizontalLayout ? new Padding(0, 0, 5, 0) : new Padding(0, 0, 0, 5);
        split.Panel2.Padding = horizontalLayout ? new Padding(5, 0, 0, 0) : new Padding(0, 5, 0, 0);
        return split;
    }

    public DevExpressSubTabs CreateSubTabs() => new();

    public static void ApplyEditorTheme(DevExpress.XtraEditors.Repository.RepositoryItemTextEdit props, ThemePalette p, Font font)
    {
        props.Appearance.BackColor = p.InputBack;
        props.Appearance.ForeColor = p.TextPrimary;
        props.Appearance.BorderColor = p.BorderStrong;
        props.Appearance.Font = font;
        props.Appearance.Options.UseBackColor = true;
        props.Appearance.Options.UseForeColor = true;
        props.Appearance.Options.UseBorderColor = true;
        props.Appearance.Options.UseFont = true;

        props.AppearanceFocused.BackColor = p.InputBack;
        props.AppearanceFocused.ForeColor = p.TextPrimary;
        props.AppearanceFocused.BorderColor = p.Accent;
        props.AppearanceFocused.Options.UseBackColor = true;
        props.AppearanceFocused.Options.UseForeColor = true;
        props.AppearanceFocused.Options.UseBorderColor = true;

        props.AppearanceReadOnly.BackColor = p.InputBack;
        props.AppearanceReadOnly.ForeColor = p.TextPrimary;
        props.AppearanceReadOnly.BorderColor = p.Border;
        props.AppearanceReadOnly.Font = font;
        props.AppearanceReadOnly.Options.UseBackColor = true;
        props.AppearanceReadOnly.Options.UseForeColor = true;
        props.AppearanceReadOnly.Options.UseBorderColor = true;
        props.AppearanceReadOnly.Options.UseFont = true;

        props.AppearanceDisabled.BackColor = p.SurfaceElevated;
        props.AppearanceDisabled.ForeColor = p.TextMuted;
        props.AppearanceDisabled.BorderColor = p.Border;
        props.AppearanceDisabled.Options.UseBackColor = true;
        props.AppearanceDisabled.Options.UseForeColor = true;
        props.AppearanceDisabled.Options.UseBorderColor = true;
    }

    public static void ApplyComboTheme(ComboBoxEdit combo, ThemePalette p)
    {
        ApplyEditorTheme(combo.Properties, p, UiTheme.Body(9.5f));
        combo.Properties.AppearanceDropDown.BackColor = p.SurfaceElevated;
        combo.Properties.AppearanceDropDown.ForeColor = p.TextPrimary;
        combo.Properties.AppearanceDropDown.Font = UiTheme.Body(9.5f);
        combo.Properties.AppearanceDropDown.Options.UseBackColor = true;
        combo.Properties.AppearanceDropDown.Options.UseForeColor = true;
        combo.Properties.AppearanceDropDown.Options.UseFont = true;
        combo.Invalidate();
    }
}
