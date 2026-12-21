using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using DevExpress.LookAndFeel;
using DevExpress.Utils;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using ProjectBrain.Application.Dashboard;
using ProjectBrain.Application.Projects;
using ProjectBrain.Desktop.Ui.Controls;
using ProjectBrain.Desktop.Ui.Theming;
using ProjectBrain.Domain.Projects;
using ProjectBrain.Domain.Planning;

namespace ProjectBrain.Desktop.Ui;

public sealed partial class MainForm
{
    private static readonly string[] StatusLabels = ["Backlog", "To do", "In progress", "Blocked", "Done"];
    private string projectsQuery = string.Empty;
    private string projectsFilter = "All projects";
    private int projectsPage;
    private int projectsViewVersion;

    private async Task ShowDashboardAsync()
    {
        var page = Page("Dashboard");
        if (selectedProjectId is null)
        {
            Render(page, Empty("Create a project to get started."));
            return;
        }

        var (analysis, memories, _, tasks) = await services.Analyzer.ReadContextAsync(RequireProject());
        var dashboard = analysis.Dashboard;
        var scan = await GetFolderAnalysisAsync(dashboard.Project.Id);
        if (!IsCurrent(page, dashboard.Project.Id)) return;

        var p = UiTheme.Current;
        var root = VisualProjectPage();

        var dashboardActions = Toolbar();
        dashboardActions.Controls.Add(VisualProjectButton("Refresh dashboard", () => RunAsync(ShowDashboardAsync), ButtonVariant.Secondary, "Refresh"));
        if (scan is null || !Directory.Exists(scan.Root))
            dashboardActions.Controls.Add(VisualProjectButton("Link project folder", () => RunAsync(() => ChooseWorkspaceFolderAsync(dashboard.Project.Id)), ButtonVariant.Secondary, "Link"));
        else
            dashboardActions.Controls.Add(VisualProjectButton("View scanned files", () =>
            {
                tabs.SelectedTabPage = Page("Workspace");
                return Task.CompletedTask;
            }, ButtonVariant.Secondary, "Open"));
        if (scan is not null && Directory.Exists(scan.Root))
        {
            dashboardActions.Controls.Add(VisualProjectButton("Smart Project Analysis", () => RunAsync(() => AnalyzeFolderAsync(dashboard.Project.Id, scan, page)), ButtonVariant.Ai, "Ollama"));
            dashboardActions.Controls.Add(VisualProjectButton("Quick Sync from Folder", () => RunAsync(() => QuickSyncFromFolderAsync(dashboard.Project.Id, scan, page)), ButtonVariant.Success, "Check"));
        }
        dashboardActions.Controls.Add(VisualProjectButton("Add task", StartTaskAsync, ButtonVariant.Primary, "Add"));
        dashboardActions.Controls.Add(VisualProjectButton("Add memory", () =>
        {
            newMemoryProject = dashboard.Project.Id;
            return OpenMemory();
        }, ButtonVariant.Secondary, "Knowledge"));
        dashboardActions.Controls.Add(VisualProjectButton("Analyze project", () =>
        {
            SelectPage("Project Analyzer");
            return Task.CompletedTask;
        }, ButtonVariant.Secondary, "Overview"));
        root.Controls.Add(dashboardActions);

        // Top 2-column hero
        var top = VisualProjectColumns(268, 62, 38);

        var summary = UiTheme.Card(new Padding(20));
        summary.Dock = DockStyle.Fill;
        summary.Margin = new Padding(0, 0, 12, 0);
        var summaryBody = VisualProjectStack(p.Surface);

        var headerRow = new FlowLayoutPanel
        {
            AutoSize = true,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = true,
            BackColor = p.Surface,
            Margin = new Padding(0, 0, 0, 6)
        };
        var projectTitle = new LabelControl
        {
            Text = dashboard.Project.Name,
            Margin = new Padding(0, 0, 10, 0)
        };
        projectTitle.Appearance.Font = UiTheme.Heading(16f);
        projectTitle.Appearance.ForeColor = p.TextPrimary;
        projectTitle.Appearance.Options.UseFont = true;
        projectTitle.Appearance.Options.UseForeColor = true;
        headerRow.Controls.Add(projectTitle);
        headerRow.Controls.Add(UiTheme.Badge($"{dashboard.DevelopmentPhase} phase", p.AccentSoft, p.Accent, showDot: true));
        var isArchived = dashboard.Project.Lifecycle == ProjectLifecycle.Archived;
        headerRow.Controls.Add(UiTheme.Badge(dashboard.Project.Lifecycle.ToString(),
            isArchived ? p.DangerSoft : p.SuccessSoft,
            isArchived ? p.Danger : p.Success, showDot: true));
        if (scan is not null && Directory.Exists(scan.Root))
        {
            var dh = scan.DocumentationHealth;
            var dhBg = dh.Confidence == ProjectBrain.Application.Folders.UnderstandingConfidence.High ? p.SuccessSoft
                : dh.Confidence == ProjectBrain.Application.Folders.UnderstandingConfidence.Medium ? p.WarningSoft : p.DangerSoft;
            var dhFg = dh.Confidence == ProjectBrain.Application.Folders.UnderstandingConfidence.High ? p.Success
                : dh.Confidence == ProjectBrain.Application.Folders.UnderstandingConfidence.Medium ? p.Warning : p.Danger;
            headerRow.Controls.Add(UiTheme.Badge($"Docs: {dh.Score}% ({dh.Confidence})", dhBg, dhFg, showDot: true));
        }
        summaryBody.Controls.Add(headerRow);

        var overviewPurpose = !string.IsNullOrWhiteSpace(dashboard.Project.Description)
            ? dashboard.Project.Description
            : scan?.DetectedPurpose;
        if (!string.IsNullOrWhiteSpace(overviewPurpose))
            summaryBody.Controls.Add(VisualProjectLabel(overviewPurpose, 9.4f, false, p.TextPrimary));

        if (scan is not null)
        {
            summaryBody.Controls.Add(VisualProjectLabel(scan.Summary, 8.8f, false, p.TextSecondary));
            var archParts = new List<string>();
            if (scan.TechStack.Count > 0) archParts.Add($"Stack: {string.Join(", ", scan.TechStack.Take(6))}");
            if (scan.Modules.Count > 0) archParts.Add($"{scan.Modules.Count} modules");
            if (scan.DataEntities.Count > 0) archParts.Add($"{scan.DataEntities.Count} entities");
            if (scan.ApiEndpoints.Count > 0) archParts.Add($"{scan.ApiEndpoints.Count} API routes");
            if (archParts.Count > 0)
                summaryBody.Controls.Add(VisualProjectLabel(string.Join("  ·  ", archParts), 8.5f, false, p.Info));
            summaryBody.Controls.Add(VisualProjectLabel($"Documented phase  ·  {scan.Phase}", 8.5f, false, p.TextMuted));
            if (scan.Warnings.Length > 0)
                summaryBody.Controls.Add(VisualProjectLabel(scan.Warnings[0], 8.5f, false, p.Warning));
        }
        else
        {
            summaryBody.Controls.Add(VisualProjectLabel("Link this project's folder to surface live Markdown requirements, file counts, and next steps.", 9.5f, false, p.TextSecondary));
        }

        var completion = dashboard.Progress?.CompletionPercent;
        var percentValue = completion.HasValue ? (int)Math.Clamp(completion.Value, 0, 100) : 0;
        var progressRow = CreateFlatPanel(p.Surface, Padding.Empty);
        progressRow.Height = 16;
        progressRow.Width = 360;
        progressRow.Margin = new Padding(0, 8, 0, 6);
        var progressBar = UiTheme.Controls.CreateProgressBar(percentValue);
        progressBar.Dock = DockStyle.Fill;
        progressRow.Controls.Add(progressBar);
        summaryBody.Controls.Add(progressRow);
        summaryBody.SizeChanged += (_, _) =>
        {
            var innerW = Math.Max(180, summaryBody.ClientSize.Width - 16);
            progressRow.Width = innerW;
            foreach (var lbl in summaryBody.Controls.OfType<LabelControl>())
                lbl.Width = innerW;
        };

        summaryBody.Controls.Add(VisualProjectLabel(completion.HasValue
            ? $"{completion.Value:0.##}% task completion   ·   {dashboard.Milestones.Completed}/{dashboard.Milestones.Total} milestones completed"
            : "No tracked tasks yet — add a task to begin tracking velocity.", 9f, false, p.TextSecondary));
        if (!dashboard.PlanningDataComplete && dashboard.MissingDataReason is not null)
            summaryBody.Controls.Add(VisualProjectLabel(dashboard.MissingDataReason, 8.5f, false, p.Warning));
        summary.Controls.Add(summaryBody);
        top.Controls.Add(summary, 0, 0);

        // Spotlight recommendation card
        var recommendation = UiTheme.Card(new Padding(20), accentStripe: p.AiAccent, elevated: true);
        recommendation.Dock = DockStyle.Fill;
        var recBody = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4,
            BackColor = p.SurfaceElevated,
            Margin = Padding.Empty
        };
        recBody.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        recBody.RowStyles.Add(new RowStyle(SizeType.Absolute, 22));
        recBody.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        recBody.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        recBody.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));

        var recEyebrow = new LabelControl { Text = "RECOMMENDED NEXT STEP", Dock = DockStyle.Fill, AutoSizeMode = LabelAutoSizeMode.None };
        recEyebrow.Appearance.Font = UiTheme.Body(8f, FontStyle.Bold);
        recEyebrow.Appearance.ForeColor = p.AiAccent;
        recEyebrow.Appearance.Options.UseFont = true;
        recEyebrow.Appearance.Options.UseForeColor = true;
        recBody.Controls.Add(recEyebrow, 0, 0);

        var next = dashboard.NextActions.Count > 0 ? dashboard.NextActions[0] : null;
        var suggestion = scan?.NextSteps.FirstOrDefault();
        var recTitle = new LabelControl
        {
            Text = next?.Title ?? suggestion?.Text ?? "No recommended task yet",
            AutoSizeMode = LabelAutoSizeMode.Vertical,
            Width = 360,
            MaximumSize = new Size(420, 0),
            UseMnemonic = false,
            Margin = new Padding(0, 4, 0, 6)
        };
        recTitle.Appearance.Font = UiTheme.Heading(13.5f);
        recTitle.Appearance.ForeColor = p.TextPrimary;
        recTitle.Appearance.Options.UseFont = true;
        recTitle.Appearance.Options.UseForeColor = true;
        recBody.Controls.Add(recTitle, 0, 1);

        var recExplain = new LabelControl
        {
            Text = next?.Explanation ?? suggestion?.Source ?? "Add a tracked task or link a repository folder to surface actionable guidance.",
            Dock = DockStyle.Fill,
            AutoSizeMode = LabelAutoSizeMode.None
        };
        recExplain.Appearance.Font = UiTheme.Body(9f);
        recExplain.Appearance.ForeColor = p.TextSecondary;
        recExplain.Appearance.TextOptions.WordWrap = WordWrap.Wrap;
        recExplain.Appearance.Options.UseFont = true;
        recExplain.Appearance.Options.UseForeColor = true;
        recExplain.Appearance.Options.UseTextOptions = true;
        recBody.Controls.Add(recExplain, 0, 2);

        if (next is null && suggestion is not null)
        {
            var draftBtn = VisualProjectButton("Draft Codex prompt", () =>
            {
                requestedPrompt = (dashboard.Project.Id, suggestion.Text);
                tabs.SelectedTabPage = Page("Prompt generator");
                return Task.CompletedTask;
            }, ButtonVariant.Primary, "Prompt");
            draftBtn.Anchor = AnchorStyles.Left;
            recBody.Controls.Add(draftBtn, 0, 3);
        }
        else
        {
            var openTasksBtn = VisualProjectButton("Open tasks →", NavigateToPlanningAsync, ButtonVariant.Primary, "Tasks");
            openTasksBtn.Anchor = AnchorStyles.Left;
            recBody.Controls.Add(openTasksBtn, 0, 3);
        }

        recommendation.Controls.Add(recBody);
        top.Controls.Add(recommendation, 1, 0);
        root.Controls.Add(top);

        var metrics = VisualProjectColumns(112, 20, 20, 20, 20, 20);
        metrics.Margin = new Padding(0, 4, 0, 12);
        metrics.Controls.Add(VisualProjectMetric("Progress", completion.HasValue ? $"{percentValue}%" : "—",
            $"{dashboard.Progress?.Finished ?? 0} finished", p.Accent, true), 0, 0);
        metrics.Controls.Add(VisualProjectMetric("Health", analysis.Health?.ToString(CultureInfo.InvariantCulture) ?? "—",
            analysis.Risk is null ? "Unrated" : $"{analysis.Risk} risk", analysis.Health < 60 ? p.Danger : p.Info, true), 1, 0);
        metrics.Controls.Add(VisualProjectMetric("Tasks", tasks.Count.ToString(CultureInfo.InvariantCulture),
            $"{dashboard.Progress?.Outstanding ?? 0} open", p.Accent, true), 2, 0);
        metrics.Controls.Add(VisualProjectMetric("Overdue", analysis.OverdueTasks.ToString(CultureInfo.InvariantCulture),
            "Open tasks", analysis.OverdueTasks > 0 ? p.Danger : p.Success, true), 3, 0);
        metrics.Controls.Add(VisualProjectMetric("Problems", analysis.OpenProblems.ToString(CultureInfo.InvariantCulture),
            $"{analysis.CriticalProblems} critical", analysis.OpenProblems > 0 ? p.Warning : p.Success, false), 4, 0);
        root.Controls.Add(metrics);
        root.Controls.SetChildIndex(metrics, 1);

        var schedule = VisualProjectColumns(232, 50, 50);
        schedule.Margin = new Padding(0, 12, 0, 12);
        var upcoming = tasks.Where(t => t.Column != BoardColumn.Done && t.DueAtUtc is { } due &&
                DateOnly.FromDateTime(due.LocalDateTime) >= analysis.AsOf)
            .OrderBy(t => t.DueAtUtc).Take(4)
            .Select(t => (t.Title, UiTheme.FormatDate(t.DueAtUtc!.Value), p.Info)).ToArray();
        schedule.Controls.Add(VisualProjectListCard("Upcoming task deadlines", upcoming,
            "No upcoming dates. Set a deadline when editing a task.", null, null, true), 0, 0);
        var breakdown = UiTheme.Card(new Padding(16));
        breakdown.Dock = DockStyle.Fill;
        var counts = Enum.GetValues<BoardColumn>().Select(column => tasks.Count(t => t.Column == column)).ToArray();
        var legend = string.Join("   ·   ", StatusLabels
            .Select((title, index) => $"{title} {counts[index]}"));
        var chart = new SparklineEdit { Dock = DockStyle.Fill, EditValue = counts, AccessibleName = "Tasks by status", ToolTip = legend };
        chart.Properties.View = new DevExpress.Sparkline.BarSparklineView();
        chart.Properties.ReadOnly = true;
        var key = VisualProjectLabel(tasks.Count == 0 ? "Add a task to see its status here." : legend, 9f, false, p.TextSecondary);
        key.Dock = DockStyle.Bottom;
        key.AutoSizeMode = LabelAutoSizeMode.Vertical;
        var chartTitle = VisualProjectLabel("Tasks by status", 11f, true, p.TextPrimary);
        chartTitle.Dock = DockStyle.Top;
        breakdown.Controls.AddRange([chart, key, chartTitle]);
        schedule.Controls.Add(breakdown, 1, 0);
        root.Controls.Add(schedule);

        // Lower 2-column detail cards
        var lower = VisualProjectColumns(310, 58, 42);
        var focusItems = dashboard.NextActions
            .Select(item => (Title: item.Title, Meta: $"{item.Priority} priority  ·  {item.Kind}", Color: p.Accent))
            .Concat(scan?.CurrentItems.Select(item => (Title: item.Text, Meta: $"Active in repo  ·  {item.Source}", Color: p.Warning)) ?? [])
            .Concat(scan?.NextSteps.Select(step => (Title: step.Text, Meta: step.Source, Color: p.AiAccent)) ?? [])
            .Take(6)
            .ToArray();

        var activityItems = dashboard.RecentActivity
            .Take(6)
            .Select(item => (Title: item.Summary, Meta: $"{UiTheme.FormatTimestamp(item.OccurredAtUtc)}  ·  {item.EntityType}", Color: p.Success))
            .Concat(dashboard.RecentActivity.Count <= 2 && scan?.Git.IsGitRepository == true
                ? scan.Git.RecentCommits.Take(5).Select(c => (Title: c.Subject, Meta: $"git {c.Hash}  ·  {c.Date}", Color: p.Info))
                : [])
            .Take(6)
            .ToArray();

        var focusCard = VisualProjectListCard("Today's focus", focusItems, "Add a task in Tasks & milestones to start planning.", "Open board →", NavigateToPlanningAsync, rightGap: true);
        var activityCard = VisualProjectListCard("Recent activity & commits", activityItems, "No activity recorded yet.", null, null, rightGap: false);
        lower.Controls.Add(focusCard, 0, 0);
        lower.Controls.Add(activityCard, 1, 0);
        root.Controls.Add(lower);

        Task OpenMemory()
        {
            librarySection = 0;
            knowledgeQuery = "";
            unresolvedOnly = false;
            SelectPage("Knowledge & decisions");
            return Task.CompletedTask;
        }
        var memoryCards = VisualProjectColumns(260, 50, 50);
        var recent = memories.OrderByDescending(m => m.UpdatedAtUtc).Take(4)
            .Select(m => (m.Value.Title, $"{m.Value.Metadata.Category} · {UiTheme.FormatTimestamp(m.UpdatedAtUtc)}", p.Info)).ToArray();
        var problems = memories.Where(m => m.Unresolved).OrderByDescending(m => m.Value.Metadata.Importance).ToArray();
        memoryCards.Controls.Add(VisualProjectListCard("Recent memories", recent, "No memories yet.",
            "Memory Center →", OpenMemory, true), 0, 0);
        memoryCards.Controls.Add(VisualProjectListCard($"Unresolved problems ({problems.Length})",
            problems.Take(4).Select(m => (m.Value.Title, m.Value.Metadata.Importance.ToString(), p.Danger)).ToArray(),
            "No open problems.", null, null, false), 1, 0);
        root.Controls.Add(memoryCards);

        // Repository Architecture & Intelligence Card (shown whenever folder is linked)
        if (scan is not null && Directory.Exists(scan.Root) &&
            (scan.Modules.Count > 0 || scan.DataEntities.Count > 0 || scan.ApiEndpoints.Count > 0 || !string.IsNullOrWhiteSpace(scan.SetupHint)))
        {
            var intelCard = UiTheme.Card(new Padding(18, 14, 18, 14), accentStripe: p.Info);
            intelCard.Width = 960;
            intelCard.AutoSize = true;
            intelCard.Margin = new Padding(0, 12, 0, 0);

            var intelStack = VisualProjectStack(p.Surface);
            intelStack.Controls.Add(VisualProjectLabel("REPOSITORY ARCHITECTURE & SIGNALS", 8.2f, true, p.Info));
            if (scan.Modules.Count > 0)
            {
                var modsText = string.Join("   ·   ", scan.Modules.Take(6).Select(m => $"{m.Name} ({m.FileCount} files)"));
                intelStack.Controls.Add(VisualProjectLabel($"Modules: {modsText}", 9f, false, p.TextPrimary));
            }
            if (scan.DataEntities.Count > 0)
                intelStack.Controls.Add(VisualProjectLabel($"Data entities ({scan.DataEntities.Count}): {string.Join(", ", scan.DataEntities.Take(16))}", 8.8f, false, p.TextSecondary));
            if (scan.ApiEndpoints.Count > 0)
                intelStack.Controls.Add(VisualProjectLabel($"API endpoints ({scan.ApiEndpoints.Count}): {string.Join(", ", scan.ApiEndpoints.Take(12))}", 8.8f, false, p.TextSecondary));
            if (!string.IsNullOrWhiteSpace(scan.SetupHint))
                intelStack.Controls.Add(VisualProjectLabel($"Setup: {scan.SetupHint.Replace("\r\n", "  |  ", StringComparison.Ordinal).Replace("\n", "  |  ", StringComparison.Ordinal)}", 8.6f, false, p.TextMuted));
            intelStack.SizeChanged += (_, _) =>
            {
                var w = Math.Max(220, intelStack.ClientSize.Width - 16);
                foreach (var lbl in intelStack.Controls.OfType<LabelControl>()) lbl.Width = w;
            };
            intelCard.Controls.Add(intelStack);
            root.Controls.Add(intelCard);
        }

        Render(page, root);
    }

    private async Task ShowProjectsAsync()
    {
        var page = Page("Projects");
        var viewVersion = ++projectsViewVersion;
        var projects = await ReadPagesAsync(offset => services.Projects.SearchAsync(
            projectsQuery, includeArchived: true, limit: 100, offset: offset));
        var filtered = projects.Where(item => projectsFilter switch
        {
            "Active" => item.Lifecycle != ProjectLifecycle.Archived,
            "Archived" => item.Lifecycle == ProjectLifecycle.Archived,
            _ => true
        }).ToArray();
        const int pageSize = 8;
        var pageCount = Math.Max(1, (filtered.Length + pageSize - 1) / pageSize);
        projectsPage = Math.Clamp(projectsPage, 0, pageCount - 1);
        var visible = filtered.Skip(projectsPage * pageSize).Take(pageSize).ToArray();
        var details = new Dictionary<Guid, ProjectDashboard>();
        foreach (var project in visible)
            details[project.Id] = await services.Dashboard.GetAsync(project.Id);
        if (IsDisposed || tabs.SelectedTabPage != page || viewVersion != projectsViewVersion) return;

        var p = UiTheme.Current;
        var root = VisualProjectPage();

        // Filter + Create bar
        var filterBar = new TableLayoutPanel
        {
            Height = 48,
            Width = 960,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = p.Canvas,
            Margin = new Padding(0, 0, 0, 6)
        };
        filterBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        filterBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        var filters = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            WrapContents = false,
            BackColor = p.Canvas,
            Padding = Padding.Empty
        };
        var search = UiTheme.TextInput(projectsQuery, "Search projects...", leadingIcon: "Search");
        search.Width = 270;
        search.Margin = new Padding(0, 2, 8, 2);
        search.AccessibleName = "Search projects by name";
        search.KeyDown += async (_, args) =>
        {
            if (args.KeyCode != Keys.Enter) return;
            args.SuppressKeyPress = true;
            projectsQuery = search.Text.Trim();
            projectsPage = 0;
            await RunAsync(ShowProjectsAsync);
        };
        filters.Controls.Add(search);

        var searchBtn = VisualProjectButton("Search", () =>
        {
            projectsQuery = search.Text.Trim();
            projectsPage = 0;
            return RunAsync(ShowProjectsAsync);
        }, ButtonVariant.Secondary, "Search");
        searchBtn.Margin = new Padding(0, 2, 12, 2);
        filters.Controls.Add(searchBtn);

        foreach (var filter in new[] { "All projects", "Active", "Archived" })
        {
            var isSelected = filter == projectsFilter;
            var button = VisualProjectButton(filter, () =>
            {
                projectsFilter = filter;
                projectsPage = 0;
                return RunAsync(ShowProjectsAsync);
            }, isSelected ? ButtonVariant.Primary : ButtonVariant.Secondary);
            button.Margin = new Padding(0, 2, 6, 2);
            button.AccessibleDescription = isSelected ? "Selected project filter" : "Filter projects";
            filters.Controls.Add(button);
        }

        var createBtn = VisualProjectButton("Create project", () => RunAsync(CreateProjectAsync), ButtonVariant.Primary, "Add");
        createBtn.Margin = new Padding(8, 2, 0, 2);
        filterBar.Controls.Add(filters, 0, 0);
        filterBar.Controls.Add(createBtn, 1, 0);
        root.Controls.Add(filterBar);

        // Management bar
        var management = Toolbar();
        management.Controls.Add(VisualProjectButton("Edit current project", () => RunAsync(EditProjectAsync), ButtonVariant.Secondary, "Edit"));
        management.Controls.Add(VisualProjectButton("Lifecycle", () => RunAsync(ChangeLifecycleAsync), ButtonVariant.Secondary, "Settings"));
        management.Controls.Add(VisualProjectButton("Development phase", () => RunAsync(ChangePhaseAsync), ButtonVariant.Secondary, "Milestone"));
        management.Controls.Add(VisualProjectButton("Archive / restore", () => RunAsync(ToggleArchiveAsync), ButtonVariant.Secondary, "Archive"));
        foreach (Control control in management.Controls) control.Enabled = selectedProjectId.HasValue;
        root.Controls.Add(management);

        if (filtered.Length == 0)
        {
            var message = projectsQuery.Length > 0
                ? "No projects match this search. Edit the search query and press Enter."
                : projectsFilter == "Archived"
                    ? "No archived projects."
                    : "No projects here yet. Create a project to get started.";
            var empty = UiTheme.Card(new Padding(24));
            empty.Height = 148;
            var emptyLbl = new LabelControl
            {
                Text = message,
                Dock = DockStyle.Fill,
                AutoSizeMode = LabelAutoSizeMode.None,
                AccessibleName = message
            };
            emptyLbl.Appearance.ForeColor = p.TextSecondary;
            emptyLbl.Appearance.Font = UiTheme.Body(10.5f);
            emptyLbl.Appearance.TextOptions.HAlignment = HorzAlignment.Center;
            emptyLbl.Appearance.TextOptions.VAlignment = VertAlignment.Center;
            emptyLbl.Appearance.Options.UseForeColor = true;
            emptyLbl.Appearance.Options.UseFont = true;
            emptyLbl.Appearance.Options.UseTextOptions = true;
            empty.Controls.Add(emptyLbl);
            root.Controls.Add(empty);
        }
        else
        {
            foreach (var project in visible)
                root.Controls.Add(VisualProjectCard(project, details[project.Id]));
        }

        // Pagination
        var pager = new FlowLayoutPanel
        {
            Height = 46,
            Width = 960,
            WrapContents = true,
            BackColor = p.Canvas,
            Margin = new Padding(0, 8, 0, 0)
        };
        var previous = VisualProjectButton("Previous", () =>
        {
            projectsPage--;
            return RunAsync(ShowProjectsAsync);
        }, ButtonVariant.Secondary);
        previous.Enabled = projectsPage > 0;
        var nextPage = VisualProjectButton("Next", () =>
        {
            projectsPage++;
            return RunAsync(ShowProjectsAsync);
        }, ButtonVariant.Secondary);
        nextPage.Enabled = projectsPage + 1 < pageCount;

        pager.Controls.Add(previous);
        var pageStatus = new LabelControl
        {
            Text = $"Page {projectsPage + 1} of {pageCount}   ·   {filtered.Length} projects",
            Padding = new Padding(8, 10, 12, 0)
        };
        pageStatus.Appearance.ForeColor = p.TextMuted;
        pageStatus.Appearance.Font = UiTheme.Body(9f);
        pageStatus.Appearance.Options.UseForeColor = true;
        pageStatus.Appearance.Options.UseFont = true;
        pager.Controls.Add(pageStatus);
        pager.Controls.Add(nextPage);
        root.Controls.Add(pager);

        Render(page, root);

        async Task<ProjectRecord> Current() => await services.Projects.GetAsync(RequireProject());
        async Task EditProjectAsync()
        {
            var original = await services.Setup.LoadSetupAsync(RequireProject());
            using var wizard = new ProjectSetupWizard(original);
            if (wizard.ShowDialog(this) != DialogResult.OK) return;
            await services.Setup.SaveSetupAsync(wizard.Value, original);
            await RefreshProjectsAsync();
        }

        async Task ChangeLifecycleAsync()
        {
            var project = await Current();
            var next = Choice("Project lifecycle", Enum.GetValues<ProjectLifecycle>().Where(value => value != ProjectLifecycle.Archived).Select(value => value.ToString()).ToArray());
            if (next is null) return;
            await services.Projects.ChangeLifecycleAsync(project.Id, project.Revision, Enum.Parse<ProjectLifecycle>(next));
            await RefreshProjectsAsync();
        }
        async Task ChangePhaseAsync()
        {
            var projectId = RequireProject();
            var phase = await services.Phases.GetAsync(projectId);
            var next = Choice("Development phase", Enum.GetNames<ProjectDevelopmentPhase>());
            if (next is null) return;
            await services.Phases.ChangeAsync(projectId, phase.Revision, Enum.Parse<ProjectDevelopmentPhase>(next));
            await RefreshCurrentPageAsync();
        }
        async Task ToggleArchiveAsync()
        {
            var project = await Current();
            var verb = project.Lifecycle == ProjectLifecycle.Archived ? "restore" : "archive";
            if (!Confirm($"{verb} project '{project.Name}'?")) return;
            if (project.Lifecycle == ProjectLifecycle.Archived)
                await services.Projects.RestoreAsync(project.Id, project.Revision);
            else
                await services.Projects.ArchiveAsync(project.Id, project.Revision);
            await RefreshProjectsAsync();
        }
    }

    private PanelControl VisualProjectCard(ProjectRecord project, ProjectDashboard dashboard)
    {
        var p = UiTheme.Current;
        var isCurrent = selectedProjectId == project.Id;
        var isArchived = project.Lifecycle == ProjectLifecycle.Archived;

        var card = UiTheme.Card(new Padding(18, 14, 18, 14), accentStripe: isCurrent ? p.Accent : null);
        card.Height = 114;
        card.Width = 950;
        card.Margin = new Padding(0, 0, 0, 10);

        var row = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 1,
            BackColor = p.Surface,
            Margin = Padding.Empty
        };
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 62));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 200));

        var initials = string.Concat(project.Name.Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(2).Select(word => char.ToUpperInvariant(word[0])));
        if (initials.Length == 0) initials = "PB";
        var avatar = new Panel
        {
            Size = new Size(48, 48),
            Anchor = AnchorStyles.None,
            BackColor = p.Surface,
            AccessibleName = $"Project {project.Name}"
        };
        avatar.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var rect = new RectangleF(1, 1, avatar.Width - 2, avatar.Height - 2);
            using var path = VectorIcons.RoundedRect(rect, 11f);
            using var brush = new SolidBrush(isArchived ? p.BorderStrong : p.Accent);
            e.Graphics.FillPath(brush, path);
            using var font = UiTheme.Mono(12f, FontStyle.Bold);
            TextRenderer.DrawText(e.Graphics, initials, font, avatar.ClientRectangle,
                isArchived ? p.TextMuted : Color.FromArgb(0x09, 0x0A, 0x09),
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        };
        row.Controls.Add(avatar, 0, 0);

        var body = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            BackColor = p.Surface,
            Padding = new Padding(8, 2, 12, 0)
        };
        body.RowStyles.Add(new RowStyle(SizeType.Absolute, 26));
        body.RowStyles.Add(new RowStyle(SizeType.Absolute, 22));
        body.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var titleLine = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, BackColor = p.Surface, Margin = Padding.Empty };
        var titleLbl = new LabelControl { Text = project.Name, Margin = new Padding(0, 1, 8, 0) };
        titleLbl.Appearance.Font = UiTheme.Heading(12.5f);
        titleLbl.Appearance.ForeColor = p.TextPrimary;
        titleLbl.Appearance.Options.UseFont = true;
        titleLbl.Appearance.Options.UseForeColor = true;
        titleLine.Controls.Add(titleLbl);
        if (isCurrent)
            titleLine.Controls.Add(UiTheme.Badge("Current", p.AccentSoft, p.Accent, showDot: true));
        body.Controls.Add(titleLine, 0, 0);

        var metaLbl = new LabelControl
        {
            Text = $"{dashboard.Progress?.Outstanding ?? 0} active tasks   ·   {dashboard.Milestones.Total} milestones   ·   Updated {UiTheme.FormatTimestamp(project.UpdatedAtUtc)}",
            Dock = DockStyle.Fill,
            AutoSizeMode = LabelAutoSizeMode.None
        };
        metaLbl.Appearance.Font = UiTheme.Caption(8.5f);
        metaLbl.Appearance.ForeColor = p.TextMuted;
        metaLbl.Appearance.TextOptions.Trimming = Trimming.EllipsisCharacter;
        metaLbl.Appearance.Options.UseFont = true;
        metaLbl.Appearance.Options.UseForeColor = true;
        metaLbl.Appearance.Options.UseTextOptions = true;
        body.Controls.Add(metaLbl, 0, 1);

        var descLbl = new LabelControl
        {
            Text = string.IsNullOrWhiteSpace(project.Description) ? "No description added yet." : project.Description,
            Dock = DockStyle.Fill,
            AutoSizeMode = LabelAutoSizeMode.None
        };
        descLbl.Appearance.Font = UiTheme.Body(9f);
        descLbl.Appearance.ForeColor = p.TextSecondary;
        descLbl.Appearance.TextOptions.Trimming = Trimming.EllipsisCharacter;
        descLbl.Appearance.Options.UseFont = true;
        descLbl.Appearance.Options.UseForeColor = true;
        descLbl.Appearance.Options.UseTextOptions = true;
        body.Controls.Add(descLbl, 0, 2);
        row.Controls.Add(body, 1, 0);

        var actions = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            BackColor = p.Surface,
            Padding = new Padding(8, 6, 0, 0)
        };
        actions.Controls.Add(UiTheme.Badge(
            isArchived ? "Archived" : dashboard.DevelopmentPhase.ToString(),
            isArchived ? p.DangerSoft : p.SuccessSoft,
            isArchived ? p.Danger : p.Success,
            showDot: true));

        var openBtn = VisualProjectButton("Open project →", () =>
        {
            var choice = projectSelector.Properties.Items.Cast<ProjectChoice>().FirstOrDefault(item => item.Id == project.Id);
            if (choice is null)
            {
                XtraMessageBox.Show(this, "Project is no longer available. Refresh the project list.", "Project Brain Lite",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return Task.CompletedTask;
            }
            projectSelector.SelectedItem = choice;
            tabs.SelectedTabPage = Page("Dashboard");
            return Task.CompletedTask;
        }, isCurrent ? ButtonVariant.Primary : ButtonVariant.Secondary, "Open");
        openBtn.Margin = new Padding(0, 8, 0, 0);
        actions.Controls.Add(openBtn);
        row.Controls.Add(actions, 2, 0);

        card.Controls.Add(row);
        return card;
    }

    private async Task CreateProjectAsync()
    {
        using var wizard = new ProjectSetupWizard();
        if (wizard.ShowDialog(this) != DialogResult.OK) return;
        selectedProjectId = await services.Setup.SaveSetupAsync(wizard.Value);
        projectsQuery = string.Empty;
        projectsFilter = "All projects";
        projectsPage = 0;
        await RefreshProjectsAsync();
    }

    private string? Choice(string title, string[] options, string? selected = null)
    {
        var p = UiTheme.Current;
        using var dialog = new XtraForm
        {
            Text = title,
            StartPosition = FormStartPosition.CenterParent,
            Size = new Size(440, 220),
            MinimumSize = new Size(400, 200),
            Font = UiTheme.Body(),
            AutoScaleMode = AutoScaleMode.Dpi,
            BackColor = p.Canvas,
            ForeColor = p.TextPrimary,
            Icon = UiTheme.AppIcon()
        };
        dialog.HandleCreated += (_, _) => UiTheme.ApplyWindowChrome(dialog);

        var header = CreateFlatPanel(p.Header, new Padding(20, 14, 20, 10));
        header.Dock = DockStyle.Top;
        header.Height = 56;
        header.Paint += (_, e) => { using var pen = new Pen(p.Border, 1f); e.Graphics.DrawLine(pen, 0, header.Height - 1, header.Width, header.Height - 1); };
        var hLbl = new LabelControl { Text = title, Dock = DockStyle.Fill, AutoSizeMode = LabelAutoSizeMode.None };
        hLbl.Appearance.Font = UiTheme.Heading(13f);
        hLbl.Appearance.ForeColor = p.TextPrimary;
        hLbl.Appearance.Options.UseFont = true;
        hLbl.Appearance.Options.UseForeColor = true;
        header.Controls.Add(hLbl);

        var content = CreateFlatPanel(p.Canvas, new Padding(20, 18, 20, 12));
        content.Dock = DockStyle.Fill;
        var combo = UiTheme.ComboBox(title);
        combo.Dock = DockStyle.Top;
        combo.Properties.Items.AddRange(options);
        if (combo.Properties.Items.Count > 0)
            combo.SelectedIndex = selected is not null && combo.Properties.Items.Contains(selected)
                ? combo.Properties.Items.IndexOf(selected) : 0;
        content.Controls.Add(combo);

        var footer = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 60, FlowDirection = FlowDirection.RightToLeft, BackColor = p.Header, Padding = new Padding(16, 12, 20, 8) };
        footer.Paint += (_, e) => { using var pen = new Pen(p.Border, 1f); e.Graphics.DrawLine(pen, 0, 0, footer.Width, 0); };
        var apply = UiTheme.Button("Apply", ButtonVariant.Primary, "Check");
        apply.DialogResult = DialogResult.OK;
        var cancel = UiTheme.Button("Cancel", ButtonVariant.Secondary);
        cancel.DialogResult = DialogResult.Cancel;
        footer.Controls.Add(apply);
        footer.Controls.Add(cancel);

        dialog.Controls.Add(content);
        dialog.Controls.Add(footer);
        dialog.Controls.Add(header);
        dialog.AcceptButton = apply;
        dialog.CancelButton = cancel;
        return dialog.ShowDialog(this) == DialogResult.OK ? combo.SelectedItem?.ToString() : null;
    }

    private Task NavigateToPlanningAsync()
    {
        tabs.SelectedTabPage = Page("Tasks & milestones");
        return Task.CompletedTask;
    }

    private static FlowLayoutPanel VisualProjectPage()
    {
        var page = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            Padding = new Padding(0, 0, 8, 14),
            BackColor = UiTheme.Canvas
        };
        NativeWindowChrome.ApplyDarkScrollbars(page, UiTheme.Current.Mode);
        page.SizeChanged += (_, _) =>
        {
            var width = Math.Max(320, page.ClientSize.Width - page.Padding.Horizontal - 6);
            foreach (Control child in page.Controls) child.Width = width;
        };
        return page;
    }

    private static FlowLayoutPanel VisualProjectStack(Color? backColor = null) => new()
    {
        Dock = DockStyle.Fill,
        FlowDirection = FlowDirection.TopDown,
        WrapContents = false,
        Padding = Padding.Empty,
        AutoScroll = true,
        BackColor = backColor ?? UiTheme.Surface
    };

    private static LabelControl VisualProjectLabel(string text, float size, bool strong = false, Color? color = null)
    {
        var lbl = new LabelControl
        {
            Text = text,
            AutoSizeMode = LabelAutoSizeMode.Vertical,
            Width = 540,
            MaximumSize = new Size(680, 0),
            UseMnemonic = false,
            Margin = new Padding(0, 0, 0, 6),
            AccessibleName = text
        };
        lbl.Appearance.Font = UiTheme.Body(size, strong ? FontStyle.Bold : FontStyle.Regular);
        lbl.Appearance.ForeColor = color ?? (strong ? UiTheme.Navy : UiTheme.Muted);
        lbl.Appearance.TextOptions.HotkeyPrefix = HKeyPrefix.None;
        lbl.Appearance.Options.UseFont = true;
        lbl.Appearance.Options.UseForeColor = true;
        lbl.Appearance.Options.UseTextOptions = true;
        return lbl;
    }

    private static DevExpressButton VisualProjectButton(string text, Func<Task> handler, ButtonVariant variant = ButtonVariant.Secondary, string? icon = null)
    {
        var button = UiTheme.Button(text, variant, icon);
        button.Click += async (_, _) => await handler();
        return button;
    }

    private static TableLayoutPanel VisualProjectColumns(int height, params float[] widths)
    {
        var panel = new TableLayoutPanel
        {
            Height = height,
            Width = 960,
            ColumnCount = widths.Length,
            RowCount = 1,
            BackColor = UiTheme.Canvas,
            Margin = Padding.Empty,
            Padding = Padding.Empty
        };
        panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        foreach (var width in widths) panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, width));
        return panel;
    }

    private static PanelControl VisualProjectMetric(string label, string value, string subtitle, Color accent, bool rightGap)
    {
        var p = UiTheme.Current;
        var panel = UiTheme.Card(new Padding(16, 12, 16, 12));
        panel.Dock = DockStyle.Fill;
        panel.Margin = new Padding(0, 0, rightGap ? 12 : 0, 0);

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 3,
            BackColor = p.Surface,
            Margin = Padding.Empty
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 20));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 20));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var headingLbl = new LabelControl { Text = label.ToUpperInvariant(), Dock = DockStyle.Fill, AutoSizeMode = LabelAutoSizeMode.None };
        headingLbl.Appearance.Font = UiTheme.Mono(7.8f, FontStyle.Bold);
        headingLbl.Appearance.ForeColor = p.TextMuted;
        headingLbl.Appearance.TextOptions.VAlignment = VertAlignment.Center;
        headingLbl.Appearance.Options.UseFont = true;
        headingLbl.Appearance.Options.UseForeColor = true;
        headingLbl.Appearance.Options.UseTextOptions = true;
        layout.Controls.Add(headingLbl, 0, 0);

        var dotHost = new Panel
        {
            Size = new Size(18, 18),
            BackColor = p.Surface,
            Anchor = AnchorStyles.Top | AnchorStyles.Right,
            AccessibleName = $"{label} status indicator"
        };
        dotHost.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using var glow = new SolidBrush(Color.FromArgb(65, accent));
            e.Graphics.FillEllipse(glow, 2, 2, 13, 13);
            using var dot = new SolidBrush(accent);
            e.Graphics.FillEllipse(dot, 5, 5, 7, 7);
        };
        layout.Controls.Add(dotHost, 1, 0);

        var valLbl = new LabelControl { Text = value, Dock = DockStyle.Fill, AutoSizeMode = LabelAutoSizeMode.None };
        valLbl.Appearance.Font = UiTheme.Heading(21f);
        valLbl.Appearance.ForeColor = p.TextPrimary;
        valLbl.Appearance.TextOptions.VAlignment = VertAlignment.Center;
        valLbl.Appearance.Options.UseFont = true;
        valLbl.Appearance.Options.UseForeColor = true;
        valLbl.Appearance.Options.UseTextOptions = true;
        layout.Controls.Add(valLbl, 0, 1);
        layout.SetColumnSpan(valLbl, 2);

        var subLbl = new LabelControl { Text = subtitle, Dock = DockStyle.Fill, AutoSizeMode = LabelAutoSizeMode.None };
        subLbl.Appearance.Font = UiTheme.Caption(8f);
        subLbl.Appearance.ForeColor = p.TextSecondary;
        subLbl.Appearance.TextOptions.VAlignment = VertAlignment.Center;
        subLbl.Appearance.Options.UseFont = true;
        subLbl.Appearance.Options.UseForeColor = true;
        subLbl.Appearance.Options.UseTextOptions = true;
        layout.Controls.Add(subLbl, 0, 2);
        layout.SetColumnSpan(subLbl, 2);

        panel.Controls.Add(layout);
        return panel;
    }

    private static PanelControl VisualProjectListCard(
        string heading,
        (string Title, string Meta, Color Color)[] rows,
        string empty,
        string? headerActionText,
        Func<Task>? headerAction,
        bool rightGap)
    {
        var p = UiTheme.Current;
        var card = UiTheme.Card(new Padding(18, 14, 18, 14));
        card.Dock = DockStyle.Fill;
        card.Margin = new Padding(0, 0, rightGap ? 12 : 0, 0);

        var outer = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = p.Surface,
            Margin = Padding.Empty
        };
        outer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        outer.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
        outer.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var head = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, BackColor = p.Surface, Margin = Padding.Empty };
        head.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        head.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        var headLbl = new LabelControl { Text = heading, Dock = DockStyle.Fill, AutoSizeMode = LabelAutoSizeMode.None, UseMnemonic = false };
        headLbl.Appearance.Font = UiTheme.Heading(12.5f);
        headLbl.Appearance.ForeColor = p.TextPrimary;
        headLbl.Appearance.TextOptions.HotkeyPrefix = HKeyPrefix.None;
        headLbl.Appearance.TextOptions.VAlignment = VertAlignment.Center;
        headLbl.Appearance.Options.UseFont = true;
        headLbl.Appearance.Options.UseForeColor = true;
        headLbl.Appearance.Options.UseTextOptions = true;
        head.Controls.Add(headLbl, 0, 0);

        if (headerActionText is not null && headerAction is not null)
        {
            var btn = UiTheme.Button(headerActionText, ButtonVariant.Ghost, compact: true);
            btn.Margin = Padding.Empty;
            btn.Click += async (_, _) => await headerAction();
            head.Controls.Add(btn, 1, 0);
        }
        outer.Controls.Add(head, 0, 0);

        var list = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoScroll = true,
            BackColor = p.Surface,
            Padding = new Padding(0, 6, 4, 0)
        };
        NativeWindowChrome.ApplyDarkScrollbars(list, p.Mode);
        if (rows.Length == 0)
        {
            var emptyLbl = new LabelControl
            {
                Text = empty,
                AutoSizeMode = LabelAutoSizeMode.Vertical,
                MaximumSize = new Size(460, 0),
                Margin = new Padding(0, 12, 0, 0)
            };
            emptyLbl.Appearance.ForeColor = p.TextMuted;
            emptyLbl.Appearance.Font = UiTheme.Body(9.5f);
            emptyLbl.Appearance.Options.UseForeColor = true;
            emptyLbl.Appearance.Options.UseFont = true;
            list.Controls.Add(emptyLbl);
        }
        else
        {
            foreach (var row in rows)
            {
                var itemCard = new DevExpressCardPanel
                {
                    Height = 52,
                    Width = 420,
                    CornerRadius = 8,
                    FillColor = p.SurfaceElevated,
                    BorderColor = p.Border,
                    AccentStripeColor = row.Color,
                    Padding = new Padding(14, 7, 10, 6),
                    Margin = new Padding(0, 0, 0, 8)
                };
                var meta = new LabelControl { Text = row.Meta, Dock = DockStyle.Bottom, Height = 16, AutoSizeMode = LabelAutoSizeMode.None };
                meta.Appearance.Font = UiTheme.Caption(8f);
                meta.Appearance.ForeColor = p.TextMuted;
                meta.Appearance.TextOptions.Trimming = Trimming.EllipsisCharacter;
                meta.Appearance.Options.UseFont = true;
                meta.Appearance.Options.UseForeColor = true;
                meta.Appearance.Options.UseTextOptions = true;

                var title = new LabelControl { Text = row.Title, Dock = DockStyle.Top, Height = 20, AutoSizeMode = LabelAutoSizeMode.None };
                title.Appearance.Font = UiTheme.Body(9.5f, FontStyle.Bold);
                title.Appearance.ForeColor = p.TextPrimary;
                title.Appearance.TextOptions.Trimming = Trimming.EllipsisCharacter;
                title.Appearance.Options.UseFont = true;
                title.Appearance.Options.UseForeColor = true;
                title.Appearance.Options.UseTextOptions = true;

                itemCard.Controls.Add(meta);
                itemCard.Controls.Add(title);
                list.Controls.Add(itemCard);
            }
            list.SizeChanged += (_, _) =>
            {
                var w = Math.Max(160, list.ClientSize.Width - 10);
                foreach (Control child in list.Controls) child.Width = w;
            };
        }
        outer.Controls.Add(list, 0, 1);
        card.Controls.Add(outer);
        return card;
    }
}
