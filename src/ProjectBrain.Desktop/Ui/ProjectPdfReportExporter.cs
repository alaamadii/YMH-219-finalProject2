using System.Drawing;
using System.Globalization;
using DevExpress.Utils;
using DevExpress.XtraPrinting;
using ProjectBrain.Application.Dashboard;
using ProjectBrain.Application.Knowledge;
using ProjectBrain.Application.Planning;
using ProjectBrain.Application.Projects;

namespace ProjectBrain.Desktop.Ui;

/// <summary>
/// Exports a structured A4 PDF project status and handover report using DevExpress XtraPrinting
/// (<see cref="PrintingSystem"/> and <see cref="Link"/>).
/// </summary>
internal static class ProjectPdfReportExporter
{
    public static void Export(
        string outputPath,
        ProjectRecord project,
        ProjectDashboard dashboard,
        IReadOnlyList<MilestoneRecord> milestones,
        IReadOnlyList<TaskSnapshot> tasks,
        IReadOnlyList<TechnicalDecisionRecord> decisions,
        IReadOnlyList<KnowledgeEntryRecord> knowledge,
        string? setupHint = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(outputPath);

        using var ps = new PrintingSystem();
        using var link = BuildLink(ps, project, dashboard, milestones, tasks, decisions, knowledge, setupHint);
        link.CreateDocument();
        var options = new PdfExportOptions
        {
            DocumentOptions =
            {
                Title = $"{project.Name} — Project Status Report",
                Author = "Project Brain Lite (DevExpress XtraPrinting)",
                Subject = "Software Project Status & Handover Report"
            }
        };
        link.ExportToPdf(outputPath, options);
    }

    public static void ExportPreviewPng(
        string outputPngPath,
        ProjectRecord project,
        ProjectDashboard dashboard,
        IReadOnlyList<MilestoneRecord> milestones,
        IReadOnlyList<TaskSnapshot> tasks,
        IReadOnlyList<TechnicalDecisionRecord> decisions,
        IReadOnlyList<KnowledgeEntryRecord> knowledge,
        string? setupHint = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(outputPngPath);
        using var ps = new PrintingSystem();
        using var link = BuildLink(ps, project, dashboard, milestones, tasks, decisions, knowledge, setupHint);
        link.CreateDocument();
        link.ExportToImage(outputPngPath, new ImageExportOptions
        {
            ExportMode = ImageExportMode.SingleFilePageByPage,
            PageRange = "1",
            Resolution = 180
        });
    }

    private static Link BuildLink(
        PrintingSystem ps,
        ProjectRecord project,
        ProjectDashboard dashboard,
        IReadOnlyList<MilestoneRecord> milestones,
        IReadOnlyList<TaskSnapshot> tasks,
        IReadOnlyList<TechnicalDecisionRecord> decisions,
        IReadOnlyList<KnowledgeEntryRecord> knowledge,
        string? setupHint)
    {
        var link = new Link(ps);

        link.PaperKind = DevExpress.Drawing.Printing.DXPaperKind.A4;
        link.Margins.Left = 48;
        link.Margins.Right = 48;
        link.Margins.Top = 54;
        link.Margins.Bottom = 54;

        link.CreateMarginalHeaderArea += (_, e) =>
        {
            var g = e.Graph;
            var width = g.ClientPageSize.Width;
            g.Font = new Font("Segoe UI", 8.5f, FontStyle.Regular);
            g.BackColor = Color.Transparent;
            g.BorderColor = Color.Transparent;
            g.DrawString(
                "PROJECT BRAIN LITE · DEVEXPRESS PDF REPORT",
                Color.FromArgb(110, 118, 129),
                new RectangleF(0, 8, width - 170, 18),
                BorderSide.None);

            var dateBrick = g.DrawString(
                DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture),
                Color.FromArgb(110, 118, 129),
                new RectangleF(width - 165, 8, 165, 18),
                BorderSide.None);
            dateBrick.HorzAlignment = HorzAlignment.Far;
        };

        link.CreateMarginalFooterArea += (_, e) =>
        {
            var g = e.Graph;
            var width = g.ClientPageSize.Width;
            g.Font = new Font("Segoe UI", 8.5f, FontStyle.Regular);
            g.BackColor = Color.Transparent;
            g.DrawString(
                "Generated deterministically from local SQLite workspace (Completed != Verified).",
                Color.FromArgb(110, 118, 129),
                new RectangleF(0, 6, width - 130, 18),
                BorderSide.None);

            var pageBrick = g.DrawPageInfo(
                PageInfo.NumberOfTotal,
                "Page {0} / {1}",
                Color.FromArgb(80, 88, 99),
                new RectangleF(0, 6, width, 18),
                BorderSide.None);
            pageBrick.HorzAlignment = HorzAlignment.Far;
            pageBrick.BackColor = Color.Transparent;
        };

        link.CreateDetailArea += (_, e) =>
        {
            var g = e.Graph;
            var width = g.ClientPageSize.Width;
            var y = 0f;

            var accent = Color.FromArgb(201, 42, 42);
            var darkText = Color.FromArgb(24, 28, 36);
            var mutedText = Color.FromArgb(88, 96, 108);
            var headerBg = Color.FromArgb(244, 246, 250);
            var borderColor = Color.FromArgb(215, 220, 228);

            var progress = dashboard.Progress;
            var completionPct = progress?.CompletionPercent ?? 0m;
            var verifiedPct = progress?.VerificationPercent ?? 0m;

            // Title Banner
            g.BackColor = Color.FromArgb(20, 24, 32);
            g.BorderColor = accent;
            var titleBanner = g.DrawString(
                $"  {project.Name}",
                Color.White,
                new RectangleF(0, y, width, 34),
                BorderSide.Left);
            titleBanner.Font = new Font("Segoe UI", 16f, FontStyle.Bold);
            titleBanner.BorderWidth = 4;
            titleBanner.VertAlignment = VertAlignment.Center;
            y += 34;

            g.BackColor = Color.FromArgb(30, 35, 46);
            var subBanner = g.DrawString(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"  Lifecycle: {project.Lifecycle}   |   Phase: {dashboard.DevelopmentPhase}   |   Progress: {completionPct:0.#}% completed, {verifiedPct:0.#}% verified"),
                Color.FromArgb(214, 220, 232),
                new RectangleF(0, y, width, 22),
                BorderSide.Left);
            subBanner.Font = new Font("Segoe UI", 9f, FontStyle.Regular);
            subBanner.BorderColor = accent;
            subBanner.BorderWidth = 4;
            subBanner.VertAlignment = VertAlignment.Center;
            y += 34;

            void AddSectionHeader(string title)
            {
                g.BackColor = headerBg;
                g.BorderColor = accent;
                var brick = g.DrawString(
                    $"  {title}",
                    darkText,
                    new RectangleF(0, y, width, 24),
                    BorderSide.Left | BorderSide.Bottom);
                brick.Font = new Font("Segoe UI", 10.5f, FontStyle.Bold);
                brick.BorderWidth = 2;
                brick.VertAlignment = VertAlignment.Center;
                y += 30;
            }

            void AddParagraph(string text, bool bold = false, Color? color = null)
            {
                var font = new Font("Segoe UI", 9.5f, bold ? FontStyle.Bold : FontStyle.Regular);
                var lines = EstimateWrappedLines(text, width - 8, 9.5f);
                var height = Math.Max(20f, lines * 16f + 6f);
                g.BackColor = Color.Transparent;
                g.BorderColor = Color.Transparent;
                var brick = g.DrawString(
                    text,
                    color ?? darkText,
                    new RectangleF(4, y, width - 8, height),
                    BorderSide.None);
                brick.Font = font;
                brick.StringFormat = new BrickStringFormat(DevExpress.Drawing.DXStringAlignment.Near, DevExpress.Drawing.DXStringAlignment.Near);
                y += height + 4;
            }

            void AddTableRow(string[] cells, float[] ratios, bool isHeader, bool alternate)
            {
                var font = new Font("Segoe UI", 8.8f, isHeader ? FontStyle.Bold : FontStyle.Regular);
                var maxLines = 1;
                for (var i = 0; i < cells.Length; i++)
                {
                    var colW = width * ratios[i] - 10;
                    maxLines = Math.Max(maxLines, EstimateWrappedLines(cells[i], colW, 8.8f));
                }
                var rowH = Math.Max(22f, maxLines * 14.5f + 8f);
                var x = 0f;
                for (var i = 0; i < cells.Length; i++)
                {
                    var colW = width * ratios[i];
                    g.BackColor = isHeader ? Color.FromArgb(232, 236, 244) : alternate ? Color.FromArgb(249, 250, 252) : Color.White;
                    g.BorderColor = borderColor;
                    var brick = g.DrawString(
                        cells[i],
                        isHeader ? darkText : Color.FromArgb(35, 42, 54),
                        new RectangleF(x, y, colW, rowH),
                        BorderSide.All);
                    brick.Font = font;
                    brick.Padding = new PaddingInfo(5, 5, 3, 3);
                    brick.VertAlignment = VertAlignment.Center;
                    x += colW;
                }
                y += rowH;
            }

            // 1. Purpose & KPI Overview
            AddSectionHeader("1. Project Overview & Metrics");
            AddParagraph(string.IsNullOrWhiteSpace(project.Description)
                ? "No project purpose has been recorded yet."
                : project.Description);

            AddTableRow(
                ["Total Tasks", "Completed", "Verified", "In Progress", "Blocked", "Milestones", "Decisions"],
                [0.14f, 0.14f, 0.14f, 0.15f, 0.13f, 0.15f, 0.15f],
                isHeader: true,
                alternate: false);
            AddTableRow(
                [
                    (progress?.Total ?? tasks.Count).ToString(CultureInfo.InvariantCulture),
                    (progress?.Completed ?? 0).ToString(CultureInfo.InvariantCulture),
                    (progress?.Verified ?? 0).ToString(CultureInfo.InvariantCulture),
                    (progress?.InProgress ?? 0).ToString(CultureInfo.InvariantCulture),
                    (progress?.Blocked ?? 0).ToString(CultureInfo.InvariantCulture),
                    milestones.Count.ToString(CultureInfo.InvariantCulture),
                    decisions.Count.ToString(CultureInfo.InvariantCulture)
                ],
                [0.14f, 0.14f, 0.14f, 0.15f, 0.13f, 0.15f, 0.15f],
                isHeader: false,
                alternate: false);
            y += 14;

            // 2. Milestones
            AddSectionHeader($"2. Milestones ({milestones.Count})");
            if (milestones.Count == 0)
            {
                AddParagraph("No milestones are recorded for this project.", color: mutedText);
            }
            else
            {
                AddTableRow(["Milestone Title", "Status", "Due Date", "Description"], [0.30f, 0.16f, 0.16f, 0.38f], true, false);
                var idx = 0;
                foreach (var ms in milestones.Take(20))
                {
                    AddTableRow(
                        [
                            ms.Title,
                            ms.Status.ToString(),
                            ms.DueAtUtc?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "—",
                            string.IsNullOrWhiteSpace(ms.Description) ? "—" : ms.Description
                        ],
                        [0.30f, 0.16f, 0.16f, 0.38f],
                        false,
                        idx++ % 2 == 1);
                }
            }
            y += 14;

            // 3. Tasks
            AddSectionHeader($"3. Tracked Tasks ({tasks.Count})");
            if (tasks.Count == 0)
            {
                AddParagraph("No tasks are recorded for this project.", color: mutedText);
            }
            else
            {
                AddTableRow(["Task Title", "Status", "Priority", "Due Date"], [0.54f, 0.18f, 0.14f, 0.14f], true, false);
                var idx = 0;
                foreach (var t in tasks.Take(40))
                {
                    AddTableRow(
                        [
                            t.Title,
                            t.Status.ToString(),
                            t.Priority.ToString(),
                            t.DueAtUtc?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "—"
                        ],
                        [0.54f, 0.18f, 0.14f, 0.14f],
                        false,
                        idx++ % 2 == 1);
                }
            }
            y += 14;

            // 4. Technical Decisions
            AddSectionHeader($"4. Technical Decisions ({decisions.Count})");
            if (decisions.Count == 0)
            {
                AddParagraph("No technical decisions are recorded.", color: mutedText);
            }
            else
            {
                AddTableRow(["Decision Title", "Status", "Rationale"], [0.32f, 0.16f, 0.52f], true, false);
                var idx = 0;
                foreach (var d in decisions.Take(15))
                {
                    AddTableRow(
                        [d.Title, d.Status.ToString(), string.IsNullOrWhiteSpace(d.Rationale) ? "—" : d.Rationale],
                        [0.32f, 0.16f, 0.52f],
                        false,
                        idx++ % 2 == 1);
                }
            }
            y += 14;

            // 5. Architecture & Knowledge Notes
            AddSectionHeader($"5. Architecture & Knowledge Notes ({knowledge.Count})");
            if (knowledge.Count == 0)
            {
                AddParagraph("No knowledge entries are recorded.", color: mutedText);
            }
            else
            {
                foreach (var k in knowledge.Take(8))
                {
                    var previewText = k.Content.Length > 260 ? $"{k.Content[..257]}..." : k.Content;
                    AddParagraph($"• {k.Title}", bold: true);
                    AddParagraph(previewText, color: mutedText);
                }
            }

            if (!string.IsNullOrWhiteSpace(setupHint))
            {
                y += 8;
                AddSectionHeader("6. Local Setup Commands");
                AddParagraph(setupHint);
            }

            if (dashboard.NextActions.Count > 0)
            {
                y += 8;
                AddSectionHeader("7. Recommended Next Actions");
                foreach (var action in dashboard.NextActions.Take(6))
                    AddParagraph($"• [{action.Priority}] {action.Title} — {action.Explanation}");
            }
        };

        return link;
    }

    private static int EstimateWrappedLines(string text, float boxWidth, float fontSize)
    {
        if (string.IsNullOrWhiteSpace(text)) return 1;
        var charsPerLine = Math.Max(14, (int)(boxWidth / (fontSize * 0.56f)));
        var totalLines = 0;
        foreach (var rawLine in text.Split('\n'))
        {
            var len = rawLine.TrimEnd('\r').Length;
            totalLines += Math.Max(1, (int)Math.Ceiling((double)len / charsPerLine));
        }
        return totalLines;
    }
}
