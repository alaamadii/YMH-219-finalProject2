using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace ProjectBrain.Desktop.Ui.Theming;

/// <summary>
/// Crisp GDI+ Lucide-inspired vector icon engine. Draws antialiased strokes on a 24x24 design grid
/// and caches rendered bitmaps so every icon is razor-sharp across DPI scales.
/// </summary>
internal static class VectorIcons
{
    private static readonly Dictionary<(string Name, int Argb, int Size), Bitmap> Cache = new();
    private static Bitmap? cachedBrandBadge;
    private static Icon? cachedAppIcon;

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool DestroyIcon(IntPtr hIcon);

    public static Image Render(string name, Color color, int size = 18)
    {
        var key = (name.ToLowerInvariant(), color.ToArgb(), size);
        if (Cache.TryGetValue(key, out var existing)) return existing;

        var bmp = new Bitmap(size, size);
        using (var g = Graphics.FromImage(bmp))
        {
            g.Clear(Color.Transparent);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;

            var scale = size / 24f;
            g.ScaleTransform(scale, scale);

            var stroke = Math.Max(1.65f, 1.9f);
            using var pen = new Pen(color, stroke)
            {
                StartCap = LineCap.Round,
                EndCap = LineCap.Round,
                LineJoin = LineJoin.Round
            };
            using var brush = new SolidBrush(color);

            DrawGlyph(g, pen, brush, name.ToLowerInvariant());
        }

        Cache[key] = bmp;
        return bmp;
    }

    /// <summary>Circular signal-coral (#ef493f) badge with dark obsidian brain icon matching AxiomNode Project Brain.</summary>
    public static Bitmap BrandEmblem(int size = 28)
    {
        if (size == 28 && cachedBrandBadge is not null) return cachedBrandBadge;

        var bmp = new Bitmap(size, size);
        using (var g = Graphics.FromImage(bmp))
        {
            g.Clear(Color.Transparent);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;

            var rect = new RectangleF(1, 1, size - 2, size - 2);
            using (var bgBrush = new SolidBrush(Color.FromArgb(0xEF, 0x49, 0x3F)))
                g.FillEllipse(bgBrush, rect);

            var inset = size * 0.2f;
            var iconScale = (size - inset * 2) / 24f;
            g.TranslateTransform(inset, inset);
            g.ScaleTransform(iconScale, iconScale);

            using var pen = new Pen(Color.FromArgb(0x09, 0x0A, 0x09), 2.1f)
            {
                StartCap = LineCap.Round,
                EndCap = LineCap.Round,
                LineJoin = LineJoin.Round
            };
            using var brush = new SolidBrush(Color.FromArgb(0x09, 0x0A, 0x09));
            DrawGlyph(g, pen, brush, "brain");
        }

        if (size == 28) cachedBrandBadge = bmp;
        return bmp;
    }

    public static Icon AppIcon()
    {
        if (cachedAppIcon is not null) return cachedAppIcon;
        using var bmp = BrandEmblem(48);
        var handle = bmp.GetHicon();
        try
        {
            cachedAppIcon = (Icon)Icon.FromHandle(handle).Clone();
            return cachedAppIcon;
        }
        finally
        {
            DestroyIcon(handle);
        }
    }

    public static GraphicsPath RoundedRect(RectangleF bounds, float radius)
    {
        var path = new GraphicsPath();
        var r = Math.Min(radius, Math.Min(bounds.Width, bounds.Height) / 2f);
        if (r <= 0.5f)
        {
            path.AddRectangle(bounds);
            return path;
        }

        var d = r * 2f;
        path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
        path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
        path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
        path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    private static void DrawGlyph(Graphics g, Pen pen, SolidBrush brush, string name)
    {
        switch (name)
        {
            case "board":
                g.DrawRectangle(pen, 3, 4, 18, 16);
                g.DrawLine(pen, 9, 4, 9, 20);
                g.DrawLine(pen, 15, 4, 15, 20);
                g.FillRectangle(brush, 5, 7, 2, 6);
                g.FillRectangle(brush, 11, 7, 2, 9);
                g.FillRectangle(brush, 17, 7, 2, 4);
                break;
            case "brain":
                // Stylized symmetric neural brain icon (24x24)
                g.DrawArc(pen, 5, 4, 7, 6.5f, 110, 175);
                g.DrawArc(pen, 4, 9.5f, 7, 7, 130, 145);
                g.DrawArc(pen, 6, 14.5f, 6, 5.5f, 85, 160);
                g.DrawArc(pen, 12, 4, 7, 6.5f, 255, 175);
                g.DrawArc(pen, 13, 9.5f, 7, 7, 265, 145);
                g.DrawArc(pen, 12, 14.5f, 6, 5.5f, 295, 160);
                g.DrawLine(pen, 12, 5.5f, 12, 19.5f);
                g.FillEllipse(brush, 7.2f, 8.2f, 2.2f, 2.2f);
                g.FillEllipse(brush, 14.6f, 8.2f, 2.2f, 2.2f);
                g.FillEllipse(brush, 8.2f, 13.6f, 2.0f, 2.0f);
                g.FillEllipse(brush, 13.8f, 13.6f, 2.0f, 2.0f);
                break;

            case "workspace":
            case "layers":
                // Layered workspace window
                g.DrawPath(pen, RoundedRect(new RectangleF(3, 4, 18, 16), 2.5f));
                g.DrawLine(pen, 3, 9, 21, 9);
                g.DrawLine(pen, 9, 9, 9, 20);
                break;

            case "overview":
            case "dashboard":
                // 4-tile dashboard grid
                g.DrawPath(pen, RoundedRect(new RectangleF(3.5f, 3.5f, 7, 7), 1.8f));
                g.DrawPath(pen, RoundedRect(new RectangleF(13.5f, 3.5f, 7, 7), 1.8f));
                g.DrawPath(pen, RoundedRect(new RectangleF(3.5f, 13.5f, 7, 7), 1.8f));
                g.DrawPath(pen, RoundedRect(new RectangleF(13.5f, 13.5f, 7, 7), 1.8f));
                break;

            case "projects":
            case "folder":
                g.DrawPath(pen, BuildFolderPath());
                break;

            case "open":
            case "folderopen":
                g.DrawPath(pen, BuildFolderPath());
                g.DrawLine(pen, 12, 14.5f, 16.5f, 10);
                g.DrawLines(pen, new[] { new PointF(13.2f, 10), new PointF(16.5f, 10), new PointF(16.5f, 13.3f) });
                break;

            case "tasks":
            case "kanban":
                // Kanban board columns
                g.DrawPath(pen, RoundedRect(new RectangleF(3.5f, 4, 4.5f, 16), 1.2f));
                g.DrawPath(pen, RoundedRect(new RectangleF(9.75f, 4, 4.5f, 11), 1.2f));
                g.DrawPath(pen, RoundedRect(new RectangleF(16, 4, 4.5f, 14), 1.2f));
                break;

            case "knowledge":
            case "book":
                // Open book
                g.DrawLines(pen, new[] { new PointF(2.5f, 5.5f), new PointF(9.5f, 5.5f), new PointF(12, 8), new PointF(14.5f, 5.5f), new PointF(21.5f, 5.5f) });
                g.DrawLines(pen, new[] { new PointF(2.5f, 5.5f), new PointF(2.5f, 18.5f), new PointF(9.5f, 18.5f), new PointF(12, 20.5f), new PointF(14.5f, 18.5f), new PointF(21.5f, 18.5f), new PointF(21.5f, 5.5f) });
                g.DrawLine(pen, 12, 8, 12, 20.5f);
                break;

            case "evidence":
            case "link":
                // Chain link
                g.DrawArc(pen, 3.5f, 8, 8.5f, 8, 90, 180);
                g.DrawLine(pen, 7.5f, 8, 10, 8);
                g.DrawLine(pen, 7.5f, 16, 10, 16);
                g.DrawArc(pen, 12, 8, 8.5f, 8, 270, 180);
                g.DrawLine(pen, 14, 8, 16.5f, 8);
                g.DrawLine(pen, 14, 16, 16.5f, 16);
                g.DrawLine(pen, 8.5f, 12, 15.5f, 12);
                break;

            case "prompt":
            case "sparkles":
            case "ai":
                // Four-point AI sparkle + secondary star
                DrawSparkle(g, pen, 11, 11.5f, 7.5f);
                DrawSparkle(g, pen, 18.5f, 5.5f, 2.8f);
                g.FillEllipse(brush, 17.5f, 17, 2.2f, 2.2f);
                break;

            case "ollama":
            case "cpu":
                // Local AI chip
                g.DrawPath(pen, RoundedRect(new RectangleF(6.5f, 6.5f, 11, 11), 2f));
                g.DrawPath(pen, RoundedRect(new RectangleF(9.8f, 9.8f, 4.4f, 4.4f), 0.8f));
                g.DrawLine(pen, 9.5f, 3.5f, 9.5f, 6.5f);
                g.DrawLine(pen, 14.5f, 3.5f, 14.5f, 6.5f);
                g.DrawLine(pen, 9.5f, 17.5f, 9.5f, 20.5f);
                g.DrawLine(pen, 14.5f, 17.5f, 14.5f, 20.5f);
                g.DrawLine(pen, 3.5f, 9.5f, 6.5f, 9.5f);
                g.DrawLine(pen, 3.5f, 14.5f, 6.5f, 14.5f);
                g.DrawLine(pen, 17.5f, 9.5f, 20.5f, 9.5f);
                g.DrawLine(pen, 17.5f, 14.5f, 20.5f, 14.5f);
                break;

            case "onboarding":
            case "package":
                // Cube / package
                g.DrawPolygon(pen, new[]
                {
                    new PointF(12, 3), new PointF(20, 7.5f), new PointF(20, 16.5f),
                    new PointF(12, 21), new PointF(4, 16.5f), new PointF(4, 7.5f)
                });
                g.DrawLines(pen, new[] { new PointF(4, 7.5f), new PointF(12, 12), new PointF(20, 7.5f) });
                g.DrawLine(pen, 12, 12, 12, 21);
                break;

            case "settings":
                // Sliders / settings
                g.DrawLine(pen, 4, 7, 20, 7);
                g.DrawLine(pen, 4, 12, 20, 12);
                g.DrawLine(pen, 4, 17, 20, 17);
                g.FillEllipse(brush, 7.5f, 5, 4, 4);
                g.FillEllipse(brush, 13.5f, 10, 4, 4);
                g.FillEllipse(brush, 8.5f, 15, 4, 4);
                break;

            case "add":
                g.DrawLine(pen, 12, 5, 12, 19);
                g.DrawLine(pen, 5, 12, 19, 12);
                break;

            case "refresh":
                g.DrawArc(pen, 4.5f, 4.5f, 15, 15, 35, 290);
                g.DrawLines(pen, new[] { new PointF(16.5f, 4.5f), new PointF(19.5f, 8), new PointF(15.2f, 8.8f) });
                break;

            case "search":
                g.DrawEllipse(pen, 4.5f, 4.5f, 11.5f, 11.5f);
                g.DrawLine(pen, 14.6f, 14.6f, 19.8f, 19.8f);
                break;

            case "edit":
                g.DrawLines(pen, new[] { new PointF(16.5f, 4.5f), new PointF(19.5f, 7.5f), new PointF(8.5f, 18.5f), new PointF(4.5f, 19.5f), new PointF(5.5f, 15.5f), new PointF(16.5f, 4.5f) });
                break;

            case "archive":
                g.DrawPath(pen, RoundedRect(new RectangleF(3.5f, 4.5f, 17, 4), 1.2f));
                g.DrawLines(pen, new[] { new PointF(5, 8.5f), new PointF(5, 19.5f), new PointF(19, 19.5f), new PointF(19, 8.5f) });
                g.DrawLine(pen, 9.5f, 13, 14.5f, 13);
                break;

            case "restore":
                g.DrawArc(pen, 5, 5, 14, 14, -40, 260);
                g.DrawLines(pen, new[] { new PointF(5, 5.5f), new PointF(5, 10), new PointF(9.5f, 10) });
                break;

            case "copy":
                g.DrawPath(pen, RoundedRect(new RectangleF(9, 9, 11, 11), 2f));
                g.DrawLines(pen, new[] { new PointF(6, 15), new PointF(4.5f, 15), new PointF(4.5f, 4.5f), new PointF(15, 4.5f), new PointF(15, 6) });
                break;

            case "generate":
            case "review":
            case "shield":
                // Shield with check
                g.DrawLines(pen, new[]
                {
                    new PointF(12, 3.5f), new PointF(19.5f, 6.5f), new PointF(19.5f, 12),
                    new PointF(12, 20.5f), new PointF(4.5f, 12), new PointF(4.5f, 6.5f), new PointF(12, 3.5f)
                });
                g.DrawLines(pen, new[] { new PointF(8.8f, 12), new PointF(11, 14.2f), new PointF(15.5f, 9.6f) });
                break;

            case "save":
                g.DrawLine(pen, 12, 4.5f, 12, 15);
                g.DrawLines(pen, new[] { new PointF(8, 11.5f), new PointF(12, 15.5f), new PointF(16, 11.5f) });
                g.DrawLines(pen, new[] { new PointF(4.5f, 16.5f), new PointF(4.5f, 19.5f), new PointF(19.5f, 19.5f), new PointF(19.5f, 16.5f) });
                break;

            case "import":
                g.DrawLine(pen, 12, 15.5f, 12, 5);
                g.DrawLines(pen, new[] { new PointF(8, 8.5f), new PointF(12, 4.5f), new PointF(16, 8.5f) });
                g.DrawLines(pen, new[] { new PointF(4.5f, 16.5f), new PointF(4.5f, 19.5f), new PointF(19.5f, 19.5f), new PointF(19.5f, 16.5f) });
                break;

            case "backup":
            case "database":
                g.DrawEllipse(pen, 4.5f, 4, 15, 4.8f);
                g.DrawLine(pen, 4.5f, 6.4f, 4.5f, 17.6f);
                g.DrawLine(pen, 19.5f, 6.4f, 19.5f, 17.6f);
                g.DrawArc(pen, 4.5f, 9.6f, 15, 4.8f, 0, 180);
                g.DrawArc(pen, 4.5f, 15.2f, 15, 4.8f, 0, 180);
                break;

            case "warning":
                g.DrawPolygon(pen, new[] { new PointF(12, 4), new PointF(20.5f, 19.5f), new PointF(3.5f, 19.5f) });
                g.DrawLine(pen, 12, 9.8f, 12, 14.2f);
                g.FillEllipse(brush, 11, 16.3f, 2, 2);
                break;

            case "check":
                g.DrawEllipse(pen, 4, 4, 16, 16);
                g.DrawLines(pen, new[] { new PointF(8.5f, 12.2f), new PointF(11, 14.7f), new PointF(16, 9.5f) });
                break;

            case "clock":
            case "timeline":
                g.DrawEllipse(pen, 4, 4, 16, 16);
                g.DrawLines(pen, new[] { new PointF(12, 8), new PointF(12, 12.2f), new PointF(15.2f, 14) });
                break;

            case "conversation":
            case "chat":
                g.DrawPath(pen, RoundedRect(new RectangleF(3.5f, 4.5f, 17, 12.5f), 3f));
                g.DrawLines(pen, new[] { new PointF(8, 17), new PointF(6, 20.5f), new PointF(11.5f, 17) });
                break;

            case "tag":
                g.DrawPolygon(pen, new[]
                {
                    new PointF(4.5f, 4.5f), new PointF(11.5f, 4.5f), new PointF(19.5f, 12.5f),
                    new PointF(12.5f, 19.5f), new PointF(4.5f, 11.5f)
                });
                g.FillEllipse(brush, 7.8f, 7.8f, 2.2f, 2.2f);
                break;

            case "milestone":
            case "flag":
                g.DrawLine(pen, 6, 4, 6, 20);
                g.DrawLines(pen, new[] { new PointF(6, 5), new PointF(18.5f, 5), new PointF(15.5f, 9.5f), new PointF(18.5f, 14), new PointF(6, 14) });
                break;

            case "sun":
                g.DrawEllipse(pen, 8, 8, 8, 8);
                g.DrawLine(pen, 12, 3, 12, 5.2f);
                g.DrawLine(pen, 12, 18.8f, 12, 21);
                g.DrawLine(pen, 3, 12, 5.2f, 12);
                g.DrawLine(pen, 18.8f, 12, 21, 12);
                g.DrawLine(pen, 5.6f, 5.6f, 7.2f, 7.2f);
                g.DrawLine(pen, 16.8f, 16.8f, 18.4f, 18.4f);
                g.DrawLine(pen, 18.4f, 5.6f, 16.8f, 7.2f);
                g.DrawLine(pen, 7.2f, 16.8f, 5.6f, 18.4f);
                break;

            case "moon":
                using (var path = new GraphicsPath())
                {
                    path.AddArc(4.5f, 4.5f, 15, 15, 25, 225);
                    path.AddArc(8.5f, 3.5f, 11.5f, 11.5f, 215, -170);
                    path.CloseFigure();
                    g.DrawPath(pen, path);
                }
                break;

            case "key":
                g.DrawEllipse(pen, 4, 8.5f, 7, 7);
                g.DrawLine(pen, 11, 12, 20, 12);
                g.DrawLine(pen, 17, 12, 17, 15.5f);
                g.DrawLine(pen, 20, 12, 20, 14.5f);
                break;

            case "chevronright":
                g.DrawLines(pen, new[] { new PointF(9.5f, 6.5f), new PointF(15, 12), new PointF(9.5f, 17.5f) });
                break;

            case "chevronleft":
                g.DrawLines(pen, new[] { new PointF(14.5f, 6.5f), new PointF(9, 12), new PointF(14.5f, 17.5f) });
                break;

            case "sidebar":
                g.DrawRectangle(pen, 3.5f, 4.5f, 17, 15);
                g.DrawLine(pen, 9.5f, 4.5f, 9.5f, 19.5f);
                break;

            default:
                g.DrawEllipse(pen, 5, 5, 14, 14);
                break;
        }
    }

    private static GraphicsPath BuildFolderPath()
    {
        var path = new GraphicsPath();
        path.AddLines(new[]
        {
            new PointF(3.5f, 6.5f),
            new PointF(9.5f, 6.5f),
            new PointF(11.5f, 9f),
            new PointF(20.5f, 9f),
            new PointF(20.5f, 18.5f),
            new PointF(3.5f, 18.5f)
        });
        path.CloseFigure();
        return path;
    }

    private static void DrawSparkle(Graphics g, Pen pen, float cx, float cy, float r)
    {
        var inner = r * 0.28f;
        var points = new[]
        {
            new PointF(cx, cy - r),
            new PointF(cx + inner, cy - inner),
            new PointF(cx + r, cy),
            new PointF(cx + inner, cy + inner),
            new PointF(cx, cy + r),
            new PointF(cx - inner, cy + inner),
            new PointF(cx - r, cy),
            new PointF(cx - inner, cy - inner)
        };
        g.DrawPolygon(pen, points);
    }
}
