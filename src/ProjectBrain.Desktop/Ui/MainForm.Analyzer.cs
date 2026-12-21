using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using ProjectBrain.Application.Dashboard;
using ProjectBrain.Desktop.Ui.Controls;
using ProjectBrain.Desktop.Ui.Theming;

namespace ProjectBrain.Desktop.Ui;

public sealed partial class MainForm
{
    private async Task ShowAnalyzerAsync()
    {
        var page = Page("Project Analyzer");
        if (selectedProjectId is not Guid id) { Render(page, Empty("Select a project to analyze.")); return; }
        var (report, memories) = await services.Analyzer.AnalyzeAsync(id);
        if (!IsCurrent(page, id)) return;
        var progress = report.Dashboard.Progress!;
        var palette = UiTheme.Current;
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, BackColor = palette.Canvas };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        void Meter(int row, string name, string text, int value)
        {
            var panel = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 1, Padding = new Padding(8) };
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            var color = row == 1 || report.Health is null ? palette.TextPrimary :
                value >= 80 ? palette.Success : value >= 60 ? palette.Warning : palette.Danger;
            panel.Controls.Add(VisualProjectLabel(text, 11, true, color), 0, 0);
            var bar = UiTheme.Controls.CreateProgressBar(value);
            bar.AccessibleName = name;
            bar.Height = 14;
            bar.Dock = DockStyle.Top;
            panel.Controls.Add(bar, 0, 1);
            layout.Controls.Add(panel, 0, row);
        }
        Meter(0, "Health score", report.Health.HasValue
            ? $"Health {report.Health}/100   ·   {report.Risk} risk"
            : "Unrated · archived or no tracked work or deadline", report.Health ?? 0);
        Meter(1, "Task completion", progress.CompletionPercent.HasValue
            ? $"Progress {progress.CompletionPercent:0.##}%   ·   {progress.Finished}/{progress.Total} finished   ·   {progress.Verified} verified"
            : "Progress unavailable · no tasks", (int)(progress.CompletionPercent ?? 0));
        var stats = Toolbar();
        stats.Controls.Add(UiTheme.Badge($"{report.OverdueTasks} overdue", palette.DangerSoft, palette.Danger));
        stats.Controls.Add(UiTheme.Badge($"{progress.Blocked} blocked", palette.WarningSoft, palette.Warning));
        stats.Controls.Add(UiTheme.Badge($"{report.OpenProblems} open problems · {report.CriticalProblems} critical", palette.DangerSoft, palette.Danger));
        stats.Controls.Add(UiTheme.Badge($"{report.KnownRemainingHours} h estimated · {report.MissingEstimates} unestimated", palette.AccentSoft, palette.Accent));
        layout.Controls.Add(stats, 0, 2);

        var sections = UiTheme.SubTabs();
        sections.Dock = DockStyle.Fill;
        var grids = new List<GridControl>();
        void AddRows(string label, IReadOnlyList<Finding> items)
        {
            var grid = Grid();
            grid.BindingContext = new BindingContext();
            grid.AccessibleName = label;
            grid.DataSource = items.ToList();
            grid.ForceInitialize();
            var view = (GridView)grid.MainView;
            view.PopulateColumns();
            view.Columns["Id"].Visible = false;
            view.Columns["Rank"].Visible = false;
            view.Columns["Target"].Width = 95;
            view.Columns["Reason"].Width = 550;
            view.OptionsView.RowAutoHeight = true;
            view.Columns["Reason"].AppearanceCell.TextOptions.WordWrap = DevExpress.Utils.WordWrap.Wrap;
            view.DoubleClick += async (_, _) => await RunAsync(() => OpenRecordAsync(grid));
            grids.Add(grid);
            sections.AddTab($"{label} ({items.Count})", grid);
        }
        AddRows("Recommended actions", report.Actions);
        AddRows("Detected issues", report.Issues);
        AddRows("Milestones", report.Milestones.Select(m => new Finding(AnalysisTarget.Milestone, m.Id,
            m.Title, $"{m.Percent}% · {m.Finished}/{m.Total} finished{(m.Overdue ? " · overdue" : "")}")).ToArray());
        var explanation = report.Health.HasValue
            ? "Start at 100. Subtract the following penalties, with a minimum score of zero.\r\n" +
              string.Join("\r\n", report.Penalties.Select(p => $"−{p.Points}   {p.Reason}").DefaultIfEmpty("No penalties.")) +
              "\r\n\r\nRisk: 80–100 Low, 60–79 Medium, 40–59 High, 0–39 Critical."
            : "No health score is assigned to archived projects or projects without tracked work or a deadline.";
        sections.AddTab("Score breakdown", UiTheme.MemoInput(explanation, readOnly: true), new Padding(12));
        layout.Controls.Add(sections, 0, 3);
        var toolbar = Toolbar();
        toolbar.Controls.Add(Action("Analyze / Refresh", () => RunAsync(ShowAnalyzerAsync), ButtonVariant.Primary, "Refresh"));
        var open = Action("Open record", () => RunAsync(() => OpenRecordAsync(grids[sections.InnerTabs.SelectedTabPageIndex])),
            ButtonVariant.Secondary, "Open");
        void UpdateOpen()
        {
            var index = sections.InnerTabs.SelectedTabPageIndex;
            open.Enabled = index >= 0 && index < grids.Count && ((GridView)grids[index].MainView).DataRowCount > 0;
        }
        sections.InnerTabs.SelectedPageChanged += (_, _) => UpdateOpen();
        toolbar.Controls.Add(open);
        Render(page, layout, toolbar);
        UpdateOpen();

        async Task OpenRecordAsync(GridControl grid)
        {
            if (((GridView)grid.MainView).GetFocusedRow() is not Finding item) return;
            string body;
            switch (item.Target)
            {
                case AnalysisTarget.Task:
                    var task = await services.Planning.GetTaskAsync(id, item.Id);
                    body = $"{task.Title}\r\n{task.Status} · {task.Priority} · Due {task.DueAtUtc?.ToLocalTime():yyyy-MM-dd}\r\n{task.BlockReason}\r\n{task.Description}\r\n{task.Plan.Checklist}\r\n{task.Plan.Notes}";
                    break;
                case AnalysisTarget.Milestone:
                    var milestone = await services.Planning.GetMilestoneAsync(id, item.Id);
                    body = $"{milestone.Title}\r\n{milestone.Status} · Due {milestone.DueAtUtc?.ToLocalTime():yyyy-MM-dd}\r\n{milestone.Description}";
                    break;
                case AnalysisTarget.Memory:
                    var memory = memories.Single(m => m.Id == item.Id).Value;
                    body = $"{memory.Title}\r\n{memory.Metadata.Importance} · {memory.Metadata.Tags}\r\n{memory.Content}";
                    break;
                default:
                    body = ProjectSetupWizard.Describe((await services.Setup.LoadSetupAsync(id)).Value);
                    break;
            }
            if (!IsCurrent(page, id)) return;
            using var dialog = new XtraForm
            {
                Text = item.Title,
                Size = new Size(620, 440),
                StartPosition = FormStartPosition.CenterParent,
                Padding = new Padding(16),
                BackColor = palette.Surface
            };
            var preview = UiTheme.MemoInput($"{item.Reason}\r\n\r\n{body}", readOnly: true);
            preview.Dock = DockStyle.Fill;
            preview.AccessibleName = "Analysis record";
            dialog.Controls.Add(preview);
            dialog.ShowDialog(this);
        }
    }
}
