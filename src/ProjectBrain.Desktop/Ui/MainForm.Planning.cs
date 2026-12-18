using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using DevExpress.Utils;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using ProjectBrain.Application.Planning;
using ProjectBrain.Application.Projects;
using ProjectBrain.Desktop.Ui.Controls;
using ProjectBrain.Desktop.Ui.Theming;
using ProjectBrain.Domain.Planning;
using PlanningTaskStatus = ProjectBrain.Domain.Planning.TaskStatus;

namespace ProjectBrain.Desktop.Ui;

public sealed partial class MainForm
{
    private static readonly string[] AllPriorities = ["All priorities"];
    private string planningQuery = "";
    private string planningStatus = "All statuses";
    private string planningPriority = "All priorities";
    private Guid? planningMilestoneId;

    private async Task ShowPlanningAsync()
    {
        var page = Page("Tasks & milestones");
        if (selectedProjectId is null) { Render(page, Empty("Select a project to manage tasks.")); return; }
        var projectId = RequireProject();
        var milestones = await ReadPagesAsync(offset => services.Planning.ListMilestonesAsync(projectId, 100, offset));
        var tasks = await ReadPagesAsync(offset => services.Planning.ListTasksAsync(projectId, 100, offset));
        var linkedFolder = Bindings.GetFolder(projectId);
        var filteredMilestones = milestones.Where(item =>
            string.IsNullOrWhiteSpace(planningQuery) ||
            item.Title.Contains(planningQuery, StringComparison.OrdinalIgnoreCase) ||
            item.Description.Contains(planningQuery, StringComparison.OrdinalIgnoreCase)).ToArray();
        var filteredTasks = tasks.Where(item =>
            (string.IsNullOrWhiteSpace(planningQuery) || item.Title.Contains(planningQuery, StringComparison.OrdinalIgnoreCase) || item.Description.Contains(planningQuery, StringComparison.OrdinalIgnoreCase)) &&
            (planningStatus == "All statuses" || item.Status.ToString() == planningStatus) &&
            (planningPriority == "All priorities" || item.Priority.ToString() == planningPriority) &&
            (!planningMilestoneId.HasValue || item.MilestoneId == planningMilestoneId)).ToArray();
        if (!IsCurrent(page, projectId)) return;

        var p = UiTheme.Current;
        var container = VerticalSections();

        // Top section: Milestones DevExpress GridControl card
        var milestoneGrid = Grid();
        milestoneGrid.AccessibleName = "Milestones";
        milestoneGrid.BindingContext = new BindingContext();
        milestoneGrid.DataSource = filteredMilestones.Select(item => new
        {
            item.Title,
            item.Description,
            Status = item.Status.ToString(),
            Due = item.DueAtUtc.HasValue ? UiTheme.FormatDate(item.DueAtUtc.Value) : "—",
            item.Id
        }).ToList();
        milestoneGrid.ForceInitialize();
        var milestoneView = (GridView)milestoneGrid.MainView;
        milestoneView.PopulateColumns();
        if (milestoneView.Columns["Id"] is { } idCol) idCol.Visible = false;
        if (milestoneView.Columns["Status"] is { } statusCol) statusCol.Width = 110;
        if (milestoneView.Columns["Due"] is { } dueCol) dueCol.Width = 120;

        var milestoneSection = UiTheme.Card(new Padding(1));
        milestoneSection.Dock = DockStyle.Fill;
        var milestoneHeader = CreateFlatPanel(p.GridHeaderBack, new Padding(14, 0, 14, 0));
        milestoneHeader.Dock = DockStyle.Top;
        milestoneHeader.Height = 40;
        milestoneHeader.Paint += (_, e) =>
        {
            using var pen = new Pen(p.Border, 1f);
            e.Graphics.DrawLine(pen, 0, milestoneHeader.Height - 1, milestoneHeader.Width, milestoneHeader.Height - 1);
        };
        var milestoneTitleFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            BackColor = p.GridHeaderBack,
            Padding = new Padding(0, 8, 0, 0)
        };
        var msTitle = new LabelControl { Text = "MILESTONES", Margin = new Padding(0, 4, 8, 0) };
        msTitle.Appearance.Font = UiTheme.Body(8.5f, FontStyle.Bold);
        msTitle.Appearance.ForeColor = p.TextSecondary;
        msTitle.Appearance.Options.UseFont = true;
        msTitle.Appearance.Options.UseForeColor = true;
        milestoneTitleFlow.Controls.Add(msTitle);
        milestoneTitleFlow.Controls.Add(UiTheme.Badge(filteredMilestones.Length.ToString(CultureInfo.InvariantCulture), p.AccentSoft, p.Accent));
        milestoneHeader.Controls.Add(milestoneTitleFlow);

        milestoneSection.Controls.Add(milestoneGrid);
        milestoneSection.Controls.Add(milestoneHeader);
        container.Panel1.Controls.Add(milestoneSection);

        // Bottom section: Project Brain Kanban board
        Guid? selectedTaskId = null;
        DevExpressKanbanCard? selectedCard = null;
        var board = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            WrapContents = false,
            FlowDirection = FlowDirection.LeftToRight,
            Padding = new Padding(0, 4, 0, 4),
            BackColor = p.Canvas
        };

        var columns = new (string Heading, PlanningTaskStatus Status, Color Color, Color Soft)[]
        {
            ("To do", PlanningTaskStatus.Planned, p.TextMuted, p.SurfaceElevated),
            ("In progress", PlanningTaskStatus.InProgress, p.Warning, p.WarningSoft),
            ("Blocked", PlanningTaskStatus.Blocked, p.Danger, p.DangerSoft),
            ("Completed", PlanningTaskStatus.Completed, p.Info, p.InfoSoft),
            ("Verified", PlanningTaskStatus.Verified, p.Success, p.SuccessSoft)
        };

        foreach (var (heading, statusValue, colColor, colSoft) in columns)
        {
            var group = filteredTasks.Where(item => item.Status == statusValue).ToArray();
            var column = new DevExpressCardPanel
            {
                Width = 228,
                Height = 380,
                Margin = new Padding(0, 0, 10, 0),
                Padding = new Padding(1),
                CornerRadius = 10,
                FillColor = p.Surface,
                BorderColor = p.Border
            };

            var colHeader = CreateFlatPanel(p.GridHeaderBack, new Padding(12, 0, 12, 0));
            colHeader.Dock = DockStyle.Top;
            colHeader.Height = 40;
            colHeader.Paint += (_, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using var dot = new SolidBrush(colColor);
                e.Graphics.FillEllipse(dot, 12, 16, 8, 8);
                using var pen = new Pen(p.Border, 1f);
                e.Graphics.DrawLine(pen, 0, colHeader.Height - 1, colHeader.Width, colHeader.Height - 1);
            };
            var colTitle = new LabelControl { Text = heading, Location = new Point(26, 11) };
            colTitle.Appearance.Font = UiTheme.Body(9.5f, FontStyle.Bold);
            colTitle.Appearance.ForeColor = p.TextPrimary;
            colTitle.Appearance.Options.UseFont = true;
            colTitle.Appearance.Options.UseForeColor = true;
            colHeader.Controls.Add(colTitle);

            var countBadge = UiTheme.Badge(group.Length.ToString(CultureInfo.InvariantCulture), colSoft, colColor);
            void PlaceBadge() => countBadge.Location = new Point(Math.Max(80, colHeader.ClientSize.Width - countBadge.Width - 10), (colHeader.ClientSize.Height - countBadge.Height) / 2);
            colHeader.SizeChanged += (_, _) => PlaceBadge();
            colHeader.Controls.Add(countBadge);
            PlaceBadge();

            var stack = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                WrapContents = false,
                FlowDirection = FlowDirection.TopDown,
                BackColor = p.Surface,
                Padding = new Padding(8, 10, 8, 8)
            };

            if (group.Length == 0)
            {
                var noTasks = new LabelControl
                {
                    Text = "No tasks",
                    Width = 200,
                    Height = 56,
                    AutoSizeMode = LabelAutoSizeMode.None
                };
                noTasks.Appearance.ForeColor = p.TextMuted;
                noTasks.Appearance.Font = UiTheme.Caption(8.5f);
                noTasks.Appearance.TextOptions.HAlignment = HorzAlignment.Center;
                noTasks.Appearance.TextOptions.VAlignment = VertAlignment.Center;
                noTasks.Appearance.Options.UseForeColor = true;
                noTasks.Appearance.Options.UseFont = true;
                noTasks.Appearance.Options.UseTextOptions = true;
                stack.Controls.Add(noTasks);
            }

            foreach (var task in group)
            {
                var (prioColor, prioSoft) = PriorityColors(task.Priority, p);
                var dueText = task.DueAtUtc.HasValue ? $"Due {UiTheme.FormatDate(task.DueAtUtc.Value)}" : null;
                var card = new DevExpressKanbanCard(
                    task.Id,
                    task.Title,
                    task.Priority.ToString(),
                    prioColor,
                    prioSoft,
                    dueText,
                    task.Status.ToString(),
                    colColor);
                card.Click += async (_, _) =>
                {
                    if (selectedCard is not null) selectedCard.Selected = false;
                    selectedTaskId = task.Id;
                    selectedCard = card;
                    card.Selected = true;
                    await RunAsync(() => ShowTaskDetailsAsync(task));
                };
                stack.Controls.Add(card);
            }

            stack.SizeChanged += (_, _) =>
            {
                var cardW = Math.Max(160, stack.ClientSize.Width - stack.Padding.Horizontal - 4);
                foreach (Control child in stack.Controls) child.Width = cardW;
            };

            column.Controls.Add(stack);
            column.Controls.Add(colHeader);
            board.Controls.Add(column);
        }

        board.SizeChanged += (_, _) =>
        {
            var height = Math.Max(220, board.ClientSize.Height - board.Padding.Vertical - 4);
            var targetWidth = Math.Max(212, (board.ClientSize.Width - 52) / 5);
            foreach (Control child in board.Controls)
            {
                child.Height = height;
                child.Width = targetWidth;
            }
        };
        container.Panel2.Controls.Add(board);

        // Clean toolbar host (Filters + Actions + optional Quick Sync banner when Board is empty)
        var showQuickSyncBanner = tasks.Count == 0 && milestones.Count == 0 && !string.IsNullOrWhiteSpace(linkedFolder) && Directory.Exists(linkedFolder);
        var toolbarHost = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            RowCount = showQuickSyncBanner ? 3 : 2,
            BackColor = p.Canvas,
            Margin = Padding.Empty,
            Padding = new Padding(0, 0, 0, 6)
        };
        toolbarHost.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        var filterRow = Toolbar();
        filterRow.Padding = new Padding(0, 2, 0, 2);
        var search = UiTheme.TextInput(planningQuery, "Search tasks & milestones...", leadingIcon: "Search");
        search.Width = 220;
        search.AccessibleName = "Search tasks and milestones";
        search.KeyDown += async (_, args) =>
        {
            if (args.KeyCode != Keys.Enter) return;
            args.SuppressKeyPress = true;
            planningQuery = search.Text.Trim();
            await RunAsync(ShowPlanningAsync);
        };
        filterRow.Controls.Add(search);

        var statusFilter = UiTheme.ComboBox("Status filter");
        statusFilter.Width = 142;
        statusFilter.Properties.Items.AddRange(AllStatuses.Concat(Enum.GetNames<PlanningTaskStatus>()).ToArray());
        statusFilter.SelectedItem = planningStatus;
        statusFilter.SelectedIndexChanged += async (_, _) =>
        {
            if (renderingPage) return;
            planningStatus = statusFilter.SelectedItem?.ToString() ?? "All statuses";
            await RunAsync(ShowPlanningAsync);
        };
        filterRow.Controls.Add(statusFilter);

        var priorityFilter = UiTheme.ComboBox("Priority filter");
        priorityFilter.Width = 144;
        priorityFilter.Properties.Items.AddRange(AllPriorities.Concat(Enum.GetNames<TaskPriority>()).ToArray());
        priorityFilter.SelectedItem = planningPriority;
        priorityFilter.SelectedIndexChanged += async (_, _) =>
        {
            if (renderingPage) return;
            planningPriority = priorityFilter.SelectedItem?.ToString() ?? "All priorities";
            await RunAsync(ShowPlanningAsync);
        };
        filterRow.Controls.Add(priorityFilter);

        var milestoneFilter = UiTheme.ComboBox("Milestone filter");
        milestoneFilter.Width = 172;
        milestoneFilter.Properties.Items.Add(new MilestoneFilterChoice(null, "All milestones"));
        foreach (var item in milestones) milestoneFilter.Properties.Items.Add(new MilestoneFilterChoice(item.Id, item.Title));
        milestoneFilter.SelectedItem = milestoneFilter.Properties.Items.Cast<MilestoneFilterChoice>()
            .FirstOrDefault(item => item.Id == planningMilestoneId) ?? milestoneFilter.Properties.Items[0];
        milestoneFilter.SelectedIndexChanged += async (_, _) =>
        {
            if (renderingPage) return;
            planningMilestoneId = (milestoneFilter.SelectedItem as MilestoneFilterChoice)?.Id;
            await RunAsync(ShowPlanningAsync);
        };
        filterRow.Controls.Add(milestoneFilter);

        filterRow.Controls.Add(Action("New task", () => RunAsync(NewTaskAsync), ButtonVariant.Primary, "Add"));
        filterRow.Controls.Add(Action("New milestone", () => RunAsync(NewMilestoneAsync), ButtonVariant.Secondary, "Milestone"));
        if (!string.IsNullOrWhiteSpace(linkedFolder) && Directory.Exists(linkedFolder))
        {
            filterRow.Controls.Add(Action("Smart Project Analysis", () => RunAsync(async () =>
            {
                var scan = await GetFolderAnalysisAsync(projectId);
                if (scan is not null && Directory.Exists(scan.Root))
                    await AnalyzeFolderAsync(projectId, scan, page);
            }), ButtonVariant.Ai, "Ollama"));
        }

        var actionRow = Toolbar();
        actionRow.Padding = new Padding(0, 2, 0, 4);
        actionRow.Controls.Add(CompactAction("Edit milestone", () => RunAsync(EditMilestoneAsync), "Edit"));
        actionRow.Controls.Add(CompactAction("Milestone status", () => RunAsync(MilestoneStatusAsync), "Milestone"));
        actionRow.Controls.Add(CompactAction("Archive milestone", () => RunAsync(ArchiveMilestoneAsync), "Archive"));
        actionRow.Controls.Add(CompactAction("Edit task", () => RunAsync(EditTaskAsync), "Edit"));
        actionRow.Controls.Add(CompactAction("Task status", () => RunAsync(TaskStatusAsync), "Check"));
        actionRow.Controls.Add(CompactAction("Dependency", () => RunAsync(DependencyAsync), "Link"));
        actionRow.Controls.Add(CompactAction("Assign milestone", () => RunAsync(AssignMilestoneAsync), "Milestone"));
        actionRow.Controls.Add(CompactAction("Archive task", () => RunAsync(ArchiveTaskAsync), "Archive"));
        actionRow.Controls.Add(CompactAction("Restore archived", () => RunAsync(RestorePlanningAsync), "Restore"));

        toolbarHost.Controls.Add(filterRow, 0, 0);
        toolbarHost.Controls.Add(actionRow, 0, 1);

        if (showQuickSyncBanner)
        {
            var banner = UiTheme.Card(new Padding(14, 8, 14, 8), accentStripe: p.AiAccent, elevated: true);
            banner.Dock = DockStyle.Fill;
            banner.Height = 56;
            banner.Margin = new Padding(0, 4, 0, 4);

            var bannerGrid = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                BackColor = p.SurfaceElevated,
                Margin = Padding.Empty
            };
            bannerGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            bannerGrid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

            var bannerText = new LabelControl
            {
                Text = "This project has a linked folder with zero tracked items on the board. Populate Milestones, Tasks, Purpose, and Decisions in one click:",
                Dock = DockStyle.Fill,
                AutoSizeMode = LabelAutoSizeMode.None,
                UseMnemonic = false
            };
            bannerText.Appearance.ForeColor = p.TextPrimary;
            bannerText.Appearance.Font = UiTheme.Body(9f, FontStyle.Bold);
            bannerText.Appearance.TextOptions.VAlignment = VertAlignment.Center;
            bannerText.Appearance.TextOptions.Trimming = Trimming.EllipsisCharacter;
            bannerText.Appearance.Options.UseForeColor = true;
            bannerText.Appearance.Options.UseFont = true;
            bannerText.Appearance.Options.UseTextOptions = true;
            bannerGrid.Controls.Add(bannerText, 0, 0);

            var bannerActions = new FlowLayoutPanel
            {
                AutoSize = true,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                BackColor = p.SurfaceElevated,
                Margin = Padding.Empty
            };
            var quickSyncBtn = Action("Quick Sync from Folder", () => RunAsync(async () =>
            {
                var scan = await GetFolderAnalysisAsync(projectId);
                if (scan is not null && Directory.Exists(scan.Root))
                    await QuickSyncFromFolderAsync(projectId, scan, page);
            }), ButtonVariant.Primary, "Check");
            quickSyncBtn.Margin = new Padding(8, 2, 0, 0);
            bannerActions.Controls.Add(quickSyncBtn);
            bannerGrid.Controls.Add(bannerActions, 1, 0);

            banner.Controls.Add(bannerGrid);
            toolbarHost.Controls.Add(banner, 0, 2);
        }

        Render(page, container, toolbarHost);

        MilestoneRecord SelectedMilestone() => milestones.First(item => item.Id == SelectedId(milestoneGrid));
        TaskSnapshot SelectedTask() => selectedTaskId is { } id
            ? tasks.First(item => item.Id == id)
            : throw new InvalidOperationException("Select a task card first.");
        async Task Reload() => await ShowPlanningAsync();

        async Task ShowTaskDetailsAsync(TaskSnapshot item)
        {
            var dependencies = await services.Planning.ListDependenciesAsync(projectId);
            var evidence = await ReadPagesAsync(offset => services.Knowledge.ListEvidenceAsync(projectId, 100, offset));
            if (!IsCurrent(page, projectId)) return;

            var prerequisites = dependencies.Where(dep => dep.TaskId == item.Id)
                .Select(dep => tasks.FirstOrDefault(task => task.Id == dep.PrerequisiteId)?.Title ?? "Archived task").ToArray();
            var references = evidence.Where(reference => reference.TaskId == item.Id).Select(reference => reference.Label).ToArray();

            var pal = UiTheme.Current;
            using var dialog = new XtraForm
            {
                Text = item.Title,
                StartPosition = FormStartPosition.CenterParent,
                Size = new Size(600, 500),
                MinimumSize = new Size(480, 380),
                Font = UiTheme.Body(),
                AutoScaleMode = AutoScaleMode.Dpi,
                BackColor = pal.Canvas,
                ForeColor = pal.TextPrimary,
                Icon = UiTheme.AppIcon()
            };
            dialog.HandleCreated += (_, _) => UiTheme.ApplyWindowChrome(dialog);

            var dlgHeader = CreateFlatPanel(pal.Header, new Padding(22, 14, 22, 10));
            dlgHeader.Dock = DockStyle.Top;
            dlgHeader.Height = 86;
            dlgHeader.Paint += (_, e) => { using var pen = new Pen(pal.Border, 1f); e.Graphics.DrawLine(pen, 0, dlgHeader.Height - 1, dlgHeader.Width, dlgHeader.Height - 1); };
            var dlgTitle = new LabelControl { Text = item.Title, Location = new Point(22, 14) };
            dlgTitle.Appearance.Font = UiTheme.Heading(14.5f);
            dlgTitle.Appearance.ForeColor = pal.TextPrimary;
            dlgTitle.Appearance.Options.UseFont = true;
            dlgTitle.Appearance.Options.UseForeColor = true;
            dlgHeader.Controls.Add(dlgTitle);

            var badgeRow = new FlowLayoutPanel { Location = new Point(22, 48), AutoSize = true, BackColor = pal.Header };
            var (pc, ps) = PriorityColors(item.Priority, pal);
            badgeRow.Controls.Add(UiTheme.Badge(item.Status.ToString(), pal.AccentSoft, pal.Accent, showDot: true));
            badgeRow.Controls.Add(UiTheme.Badge($"{item.Priority} priority", ps, pc));
            if (item.DueAtUtc.HasValue)
                badgeRow.Controls.Add(UiTheme.Badge($"Due {UiTheme.FormatDate(item.DueAtUtc.Value)}", pal.SurfaceElevated, pal.TextSecondary));
            dlgHeader.Controls.Add(badgeRow);

            var detailsText = (string.IsNullOrWhiteSpace(item.Description) ? "No description recorded." : item.Description) +
                $"\r\n\r\nBlocker: {item.BlockReason ?? "None"}\r\n" +
                $"Prerequisites: {string.Join(", ", prerequisites.DefaultIfEmpty("None"))}\r\n" +
                $"Evidence references: {string.Join(", ", references.DefaultIfEmpty("None"))}";

            var bodyPanel = CreateFlatPanel(pal.Canvas, new Padding(22, 16, 22, 14));
            bodyPanel.Dock = DockStyle.Fill;
            var callout = UiTheme.Card(new Padding(14, 10, 14, 10), accentStripe: pal.Warning, elevated: true);
            callout.Dock = DockStyle.Bottom;
            callout.Height = 64;
            var calloutLbl = new LabelControl
            {
                Text = "Completed ≠ Verified — Evidence is informational only. Review requirements and evidence before explicitly marking a task Verified.",
                Dock = DockStyle.Fill,
                AutoSizeMode = LabelAutoSizeMode.None
            };
            calloutLbl.Appearance.ForeColor = pal.TextSecondary;
            calloutLbl.Appearance.Font = UiTheme.Caption(8.5f);
            calloutLbl.Appearance.TextOptions.WordWrap = WordWrap.Wrap;
            calloutLbl.Appearance.Options.UseForeColor = true;
            calloutLbl.Appearance.Options.UseFont = true;
            calloutLbl.Appearance.Options.UseTextOptions = true;
            callout.Controls.Add(calloutLbl);

            var body = UiTheme.MemoInput(detailsText, readOnly: true);
            body.Dock = DockStyle.Fill;
            body.Margin = new Padding(0, 0, 0, 12);
            body.AccessibleName = $"Details for {item.Title}";

            var spacer = CreateFlatPanel(pal.Canvas, Padding.Empty);
            spacer.Dock = DockStyle.Bottom;
            spacer.Height = 12;
            bodyPanel.Controls.Add(body);
            bodyPanel.Controls.Add(spacer);
            bodyPanel.Controls.Add(callout);

            var footer = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 64, FlowDirection = FlowDirection.RightToLeft, BackColor = pal.Header, Padding = new Padding(16, 13, 22, 8) };
            footer.Paint += (_, e) => { using var pen = new Pen(pal.Border, 1f); e.Graphics.DrawLine(pen, 0, 0, footer.Width, 0); };
            var close = UiTheme.Button("Close", ButtonVariant.Secondary);
            close.DialogResult = DialogResult.Cancel;
            footer.Controls.Add(close);
            if (item.Status == PlanningTaskStatus.Completed)
            {
                var verify = UiTheme.Button("Mark Verified", ButtonVariant.Success, "Check");
                verify.DialogResult = DialogResult.OK;
                footer.Controls.Add(verify);
                dialog.AcceptButton = verify;
            }
            dialog.CancelButton = close;
            dialog.Controls.Add(bodyPanel);
            dialog.Controls.Add(footer);
            dialog.Controls.Add(dlgHeader);

            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            if (!Confirm($"Mark '{item.Title}' Verified after reviewing its work and evidence?")) return;
            await services.Planning.ChangeTaskStatusAsync(projectId, item.Id, item.Revision, PlanningTaskStatus.Verified, null);
            await Reload();
        }

        async Task NewMilestoneAsync()
        {
            using var dialog = new EntryDialog("New milestone", ("Title", "", false), ("Description", "", true), ("Due date (YYYY-MM-DD, optional)", "", false));
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            await services.Planning.CreateMilestoneAsync(projectId, dialog.Value("Title"), dialog.Value("Description"), ParseDue(dialog.Value("Due date (YYYY-MM-DD, optional)")));
            planningQuery = "";
            planningMilestoneId = null;
            await Reload();
        }
        async Task EditMilestoneAsync()
        {
            var item = SelectedMilestone();
            var title = item.Title;
            var description = item.Description;
            var due = item.DueAtUtc?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "";
            while (true)
            {
                using var dialog = new EntryDialog("Edit milestone", ("Title", title, false), ("Description", description, true),
                    ("Due date (YYYY-MM-DD, optional)", due, false));
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                title = dialog.Value("Title");
                description = dialog.Value("Description");
                due = dialog.Value("Due date (YYYY-MM-DD, optional)");
                try
                {
                    await services.Planning.UpdateMilestoneAsync(projectId, item.Id, item.Revision, title, description, ParseDue(due));
                    break;
                }
                catch (MilestoneConcurrencyException)
                {
                    item = await services.Planning.GetMilestoneAsync(projectId, item.Id);
                    XtraMessageBox.Show(this, $"This milestone changed elsewhere. Your edits are preserved. Current title: {item.Title}. Review before saving again.",
                        "Review milestone changes", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            }
            await Reload();
        }
        async Task MilestoneStatusAsync()
        {
            var item = SelectedMilestone();
            var choice = Choice("Milestone status", Enum.GetNames<MilestoneStatus>());
            if (choice is null) return;
            await services.Planning.ChangeMilestoneStatusAsync(projectId, item.Id, item.Revision, Enum.Parse<MilestoneStatus>(choice));
            await Reload();
        }
        async Task NewTaskAsync()
        {
            using var dialog = new EntryDialog("New task", ("Title", "", false), ("Description", "", true), ("Due date (YYYY-MM-DD, optional)", "", false));
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            var priority = Choice("Priority", Enum.GetNames<TaskPriority>());
            if (priority is null) return;
            await services.Planning.CreateTaskAsync(projectId, dialog.Value("Title"), dialog.Value("Description"), Enum.Parse<TaskPriority>(priority), ParseDue(dialog.Value("Due date (YYYY-MM-DD, optional)")));
            planningQuery = "";
            planningStatus = "All statuses";
            planningPriority = "All priorities";
            planningMilestoneId = null;
            await Reload();
        }
        async Task EditTaskAsync()
        {
            var item = SelectedTask();
            var title = item.Title;
            var description = item.Description;
            var due = item.DueAtUtc?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "";
            var priority = item.Priority.ToString();
            while (true)
            {
                using var dialog = new EntryDialog("Edit task", ("Title", title, false), ("Description", description, true),
                    ("Due date (YYYY-MM-DD, optional)", due, false));
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                title = dialog.Value("Title");
                description = dialog.Value("Description");
                due = dialog.Value("Due date (YYYY-MM-DD, optional)");
                var choice = Choice("Priority", Enum.GetNames<TaskPriority>(), priority);
                if (choice is null) return;
                priority = choice;
                try
                {
                    await services.Planning.UpdateTaskAsync(projectId, item.Id, item.Revision, title, description, Enum.Parse<TaskPriority>(priority), ParseDue(due));
                    break;
                }
                catch (TaskConcurrencyException)
                {
                    item = await services.Planning.GetTaskAsync(projectId, item.Id);
                    XtraMessageBox.Show(this, $"This task changed elsewhere. Your edits are preserved. Current title: {item.Title}; priority: {item.Priority}; status: {item.Status}. Review before saving again.",
                        "Review task changes", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            }
            await Reload();
        }
        async Task TaskStatusAsync()
        {
            var item = SelectedTask();
            var choice = Choice("Task status", Enum.GetNames<PlanningTaskStatus>());
            if (choice is null) return;
            string? reason = null;
            if (choice == nameof(PlanningTaskStatus.Blocked))
            {
                using var dialog = new EntryDialog("Blocker", ("Reason", item.BlockReason ?? "", true));
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                reason = dialog.Value("Reason");
            }
            if (choice == nameof(PlanningTaskStatus.Verified) && !Confirm("Verify this task? Evidence alone does not verify completion.")) return;
            await services.Planning.ChangeTaskStatusAsync(projectId, item.Id, item.Revision, Enum.Parse<PlanningTaskStatus>(choice), reason);
            await Reload();
        }
        async Task AssignMilestoneAsync()
        {
            var item = SelectedTask();
            var options = NoMilestone.Concat(milestones.Select(m => $"{m.Title} [{m.Id}]")).ToArray();
            var choice = Choice("Assign milestone", options);
            if (choice is null) return;
            Guid? milestoneId = choice == "(None)" ? null : Guid.Parse(choice[(choice.LastIndexOf('[') + 1)..^1]);
            await services.Planning.AssignMilestoneAsync(projectId, item.Id, item.Revision, milestoneId);
            await Reload();
        }
        async Task DependencyAsync()
        {
            var item = SelectedTask();
            var dependencies = await services.Planning.ListDependenciesAsync(projectId);
            var options = tasks.Where(task => task.Id != item.Id).Select(task => $"{task.Title} [{task.Id}]").ToArray();
            if (options.Length == 0) throw new InvalidOperationException("Create another task before adding a dependency.");
            var choice = Choice("Prerequisite task", options);
            if (choice is null) return;
            var prerequisiteId = Guid.Parse(choice[(choice.LastIndexOf('[') + 1)..^1]);
            if (dependencies.Any(dep => dep.TaskId == item.Id && dep.PrerequisiteId == prerequisiteId))
            {
                if (Confirm("Remove this dependency?")) await services.Planning.RemoveDependencyAsync(projectId, item.Id, prerequisiteId);
            }
            else
            {
                await services.Planning.AddDependencyAsync(projectId, item.Id, prerequisiteId);
            }
            await Reload();
        }
        async Task ArchiveMilestoneAsync()
        {
            var item = SelectedMilestone();
            if (!Confirm($"Archive milestone '{item.Title}'?")) return;
            await services.Archive.ArchiveAsync(projectId, ProjectContentType.Milestone, item.Id);
            await Reload();
        }
        async Task ArchiveTaskAsync()
        {
            var item = SelectedTask();
            if (!Confirm($"Archive task '{item.Title}'?")) return;
            await services.Archive.ArchiveAsync(projectId, ProjectContentType.Task, item.Id);
            await Reload();
        }
        async Task RestorePlanningAsync()
        {
            var archived = (await services.Archive.ListArchivedAsync(projectId))
                .Where(item => item.Type is ProjectContentType.Milestone or ProjectContentType.Task).ToArray();
            if (archived.Length == 0) throw new InvalidOperationException("No archived milestones or tasks.");
            var choice = Choice("Restore archived content", archived.Select(item => $"{item.Type}: {item.Label} [{item.Id}]").ToArray());
            if (choice is null || !Confirm($"Restore {choice}?")) return;
            var id = Guid.Parse(choice[(choice.LastIndexOf('[') + 1)..^1]);
            var item = archived.First(row => row.Id == id);
            await services.Archive.RestoreAsync(projectId, item.Type, id);
            await Reload();
        }
    }

    private static DevExpressButton CompactAction(string text, Func<Task> handler, string? icon = null)
    {
        var button = UiTheme.Button(text, ButtonVariant.Secondary, icon ?? UiTheme.ActionIcon(text), compact: true);
        button.AccessibleName = text;
        button.MinimumSize = new Size(44, 32);
        button.Click += async (_, _) => await handler();
        return button;
    }

    private static (Color Foreground, Color Soft) PriorityColors(TaskPriority priority, ThemePalette p) => priority switch
    {
        TaskPriority.Critical => (p.Danger, p.DangerSoft),
        TaskPriority.High => (p.Warning, p.WarningSoft),
        TaskPriority.Medium => (p.Accent, p.AccentSoft),
        _ => (p.TextSecondary, p.Surface)
    };

    private static Guid? TrySelectedId(GridControl grid)
    {
        if (grid.MainView is GridView view && view.FocusedRowHandle >= 0 && view.GetFocusedRowCellValue("Id") is Guid id)
            return id;
        return null;
    }

    private static Guid SelectedId(GridControl grid) =>
        TrySelectedId(grid) ?? throw new InvalidOperationException("Select a row first.");

    private sealed record MilestoneFilterChoice(Guid? Id, string Title)
    {
        public override string ToString() => Title;
    }

    private static DateTimeOffset? ParseDue(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        if (!DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture,
            DateTimeStyles.None, out var date))
            throw new ArgumentException("Enter a due date as YYYY-MM-DD.");
        return new DateTimeOffset(date.ToDateTime(TimeOnly.MinValue), TimeZoneInfo.Local.GetUtcOffset(date.ToDateTime(TimeOnly.MinValue))).ToUniversalTime();
    }
}
