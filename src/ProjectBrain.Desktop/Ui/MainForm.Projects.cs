using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using ProjectBrain.Application.Dashboard;
using ProjectBrain.Application.Projects;
using ProjectBrain.Desktop.Ui.Controls;
using ProjectBrain.Desktop.Ui.Theming;
using ProjectBrain.Domain.Projects;

namespace ProjectBrain.Desktop.Ui;

public sealed partial class MainForm
{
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

        var dashboard = await services.Dashboard.GetAsync(RequireProject());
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
                tabs.SelectedTab = Page("Workspace");
                return Task.CompletedTask;
            }, ButtonVariant.Secondary, "Open"));
        if (scan?.DocumentExcerpts.Count > 0)
            dashboardActions.Controls.Add(VisualProjectButton("Analyze with Ollama", () => RunAsync(() => AnalyzeFolderAsync(dashboard.Project.Id, scan, page)), ButtonVariant.Ai, "Ollama"));
        dashboardActions.Controls.Add(VisualProjectButton("Add task", NavigateToPlanningAsync, ButtonVariant.Primary, "Add"));
        root.Controls.Add(dashboardActions);

        // Top 2-column hero
        var top = VisualProjectColumns(232, 62, 38);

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
        headerRow.Controls.Add(new Label
        {
            Text = dashboard.Project.Name,
            AutoSize = true,
            Font = UiTheme.Heading(16f),
            ForeColor = p.TextPrimary,
            BackColor = p.Surface,
            Margin = new Padding(0, 0, 10, 0)
        });
        headerRow.Controls.Add(UiTheme.Badge($"{dashboard.DevelopmentPhase} phase", p.AccentSoft, p.Accent, showDot: true));
        var isArchived = dashboard.Project.Lifecycle == ProjectLifecycle.Archived;
        headerRow.Controls.Add(UiTheme.Badge(dashboard.Project.Lifecycle.ToString(),
            isArchived ? p.DangerSoft : p.SuccessSoft,
            isArchived ? p.Danger : p.Success, showDot: true));
        summaryBody.Controls.Add(headerRow);

        if (scan is not null)
        {
            summaryBody.Controls.Add(VisualProjectLabel(scan.Summary, 9.5f, false, p.TextPrimary));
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
        var progressRow = new Panel { Height = 16, Width = 360, BackColor = p.Surface, Margin = new Padding(0, 8, 0, 6) };
        var progressBar = UiTheme.Controls.CreateProgressBar(percentValue);
        progressBar.Dock = DockStyle.Fill;
        progressRow.Controls.Add(progressBar);
        summaryBody.Controls.Add(progressRow);
        summaryBody.SizeChanged += (_, _) => progressRow.Width = Math.Max(140, summaryBody.ClientSize.Width - 16);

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

        recBody.Controls.Add(new Label
        {
            Text = "RECOMMENDED NEXT STEP",
            Dock = DockStyle.Fill,
            Font = UiTheme.Body(8f, FontStyle.Bold),
            ForeColor = p.AiAccent,
            BackColor = p.SurfaceElevated
        }, 0, 0);

        var next = dashboard.NextActions.Count > 0 ? dashboard.NextActions[0] : null;
        var suggestion = scan?.NextSteps.FirstOrDefault();
        recBody.Controls.Add(new Label
        {
            Text = next?.Title ?? suggestion?.Text ?? "No recommended task yet",
            AutoSize = true,
            MaximumSize = new Size(420, 0),
            Font = UiTheme.Heading(13.5f),
            ForeColor = p.TextPrimary,
            BackColor = p.SurfaceElevated,
            Margin = new Padding(0, 4, 0, 6)
        }, 0, 1);

        recBody.Controls.Add(new Label
        {
            Text = next?.Explanation ?? suggestion?.Source ?? "Add a tracked task or link a repository folder to surface actionable guidance.",
            Dock = DockStyle.Fill,
            Font = UiTheme.Body(9f),
            ForeColor = p.TextSecondary,
            BackColor = p.SurfaceElevated
        }, 0, 2);

        if (next is null && suggestion is not null)
        {
            var draftBtn = VisualProjectButton("Draft Codex prompt", () =>
            {
                requestedPrompt = (dashboard.Project.Id, suggestion.Text);
                tabs.SelectedTab = Page("Prompt generator");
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

        // 4 KPI Metric Tiles (AxiomNode Metric card style with glowing indicator dot)
        var metrics = VisualProjectColumns(104, 25, 25, 25, 25);
        metrics.Margin = new Padding(0, 12, 0, 12);
        metrics.Controls.Add(VisualProjectMetric("Active tasks", dashboard.Progress?.Outstanding ?? 0, "Open work items", p.Accent, rightGap: true), 0, 0);
        metrics.Controls.Add(VisualProjectMetric("Completed", dashboard.Progress?.Completed ?? 0, "Awaiting review", p.Info, rightGap: true), 1, 0);
        metrics.Controls.Add(VisualProjectMetric("Verified", dashboard.Progress?.Verified ?? 0, "Explicitly confirmed", p.Success, rightGap: true), 2, 0);
        metrics.Controls.Add(VisualProjectMetric("Blockers", dashboard.Blockers.Count, "Need attention", p.Warning, rightGap: false), 3, 0);
        root.Controls.Add(metrics);

        // Lower 2-column detail cards
        var lower = VisualProjectColumns(310, 58, 42);
        var focusItems = dashboard.NextActions
            .Select(item => (Title: item.Title, Meta: $"{item.Priority} priority  ·  {item.Kind}", Color: p.Accent))
            .Concat(scan?.NextSteps.Select(step => (Title: step.Text, Meta: step.Source, Color: p.AiAccent)) ?? [])
            .Take(5)
            .ToArray();

        var activityItems = dashboard.RecentActivity
            .Take(6)
            .Select(item => (Title: item.Summary, Meta: $"{UiTheme.FormatTimestamp(item.OccurredAtUtc)}  ·  {item.EntityType}", Color: p.Success))
            .ToArray();

        var focusCard = VisualProjectListCard("Today's focus", focusItems, "No actionable tasks yet. Add tasks in Planning to populate your focus queue.", "Open board →", NavigateToPlanningAsync, rightGap: true);
        var activityCard = VisualProjectListCard("Recent activity", activityItems, "No activity recorded yet.", null, null, rightGap: false);
        lower.Controls.Add(focusCard, 0, 0);
        lower.Controls.Add(activityCard, 1, 0);
        root.Controls.Add(lower);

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
        if (IsDisposed || tabs.SelectedTab != page || viewVersion != projectsViewVersion) return;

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
        var search = new TextBox
        {
            Width = 260,
            PlaceholderText = "Search projects...",
            Text = projectsQuery,
            AccessibleName = "Search projects by name"
        };
        search.KeyDown += async (_, args) =>
        {
            if (args.KeyCode != Keys.Enter) return;
            args.SuppressKeyPress = true;
            projectsQuery = search.Text.Trim();
            projectsPage = 0;
            await RunAsync(ShowProjectsAsync);
        };
        var searchFrame = UiTheme.InputFrame(search, "Search");
        searchFrame.Width = 270;
        searchFrame.Margin = new Padding(0, 2, 8, 2);
        filters.Controls.Add(searchFrame);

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
            empty.Controls.Add(new Label
            {
                Text = message,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleCenter,
                ForeColor = p.TextSecondary,
                BackColor = p.Surface,
                Font = UiTheme.Body(10.5f),
                AccessibleName = message
            });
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
        pager.Controls.Add(new Label
        {
            Text = $"Page {projectsPage + 1} of {pageCount}   ·   {filtered.Length} projects",
            AutoSize = true,
            ForeColor = p.TextMuted,
            BackColor = p.Canvas,
            Font = UiTheme.Body(9f),
            Padding = new Padding(8, 10, 12, 0)
        });
        pager.Controls.Add(nextPage);
        root.Controls.Add(pager);

        Render(page, root);

        async Task<ProjectRecord> Current() => await services.Projects.GetAsync(RequireProject());
        async Task EditProjectAsync()
        {
            var project = await Current();
            var name = project.Name;
            var description = project.Description;
            while (true)
            {
                using var dialog = new EntryDialog("Edit project", ("Name", name, false), ("Description", description, true));
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                name = dialog.Value("Name");
                description = dialog.Value("Description");
                try
                {
                    await services.Projects.UpdateDetailsAsync(project.Id, project.Revision, name, description);
                    break;
                }
                catch (ProjectConcurrencyException)
                {
                    project = await Current();
                    MessageBox.Show(this, $"This project changed in another operation. Your edits are preserved in the dialog.\n\nCurrent name: {project.Name}\nCurrent description: {project.Description}\n\nReview the latest values before saving again.",
                        "Review project changes", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            }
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

    private Panel VisualProjectCard(ProjectRecord project, ProjectDashboard dashboard)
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
        titleLine.Controls.Add(new Label
        {
            Text = project.Name,
            AutoSize = true,
            Font = UiTheme.Heading(12.5f),
            ForeColor = p.TextPrimary,
            BackColor = p.Surface,
            Margin = new Padding(0, 1, 8, 0)
        });
        if (isCurrent)
            titleLine.Controls.Add(UiTheme.Badge("Current", p.AccentSoft, p.Accent, showDot: true));
        body.Controls.Add(titleLine, 0, 0);

        body.Controls.Add(new Label
        {
            Text = $"{dashboard.Progress?.Outstanding ?? 0} active tasks   ·   {dashboard.Milestones.Total} milestones   ·   Updated {UiTheme.FormatTimestamp(project.UpdatedAtUtc)}",
            Dock = DockStyle.Fill,
            AutoEllipsis = true,
            Font = UiTheme.Caption(8.5f),
            ForeColor = p.TextMuted,
            BackColor = p.Surface
        }, 0, 1);

        body.Controls.Add(new Label
        {
            Text = string.IsNullOrWhiteSpace(project.Description) ? "No description added yet." : project.Description,
            Dock = DockStyle.Fill,
            AutoEllipsis = true,
            Font = UiTheme.Body(9f),
            ForeColor = p.TextSecondary,
            BackColor = p.Surface
        }, 0, 2);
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
            var choice = projectSelector.Items.Cast<ProjectChoice>().FirstOrDefault(item => item.Id == project.Id);
            if (choice is null)
            {
                MessageBox.Show(this, "Project is no longer available. Refresh the project list.", "Project Brain Lite",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return Task.CompletedTask;
            }
            projectSelector.SelectedItem = choice;
            tabs.SelectedTab = Page("Dashboard");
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
        using var dialog = new EntryDialog("New project", ("Name", "", false), ("Description", "", true));
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        var project = await services.Projects.CreateAsync(dialog.Value("Name"), dialog.Value("Description"));
        selectedProjectId = project.Id;
        projectsQuery = string.Empty;
        projectsFilter = "All projects";
        projectsPage = 0;
        await RefreshProjectsAsync();
    }

    private string? Choice(string title, string[] options, string? selected = null)
    {
        var p = UiTheme.Current;
        using var dialog = new Form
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

        var header = new Panel { Dock = DockStyle.Top, Height = 56, BackColor = p.Header, Padding = new Padding(20, 14, 20, 10) };
        header.Paint += (_, e) => { using var pen = new Pen(p.Border, 1f); e.Graphics.DrawLine(pen, 0, header.Height - 1, header.Width, header.Height - 1); };
        header.Controls.Add(new Label { Text = title, Dock = DockStyle.Fill, Font = UiTheme.Heading(13f), ForeColor = p.TextPrimary, BackColor = p.Header });

        var content = new Panel { Dock = DockStyle.Fill, Padding = new Padding(20, 18, 20, 12), BackColor = p.Canvas };
        var combo = new ModernComboBox { AccessibleName = title };
        combo.Items.AddRange(options);
        if (combo.Items.Count > 0) combo.SelectedIndex = selected is not null && combo.Items.Contains(selected)
            ? combo.Items.IndexOf(selected) : 0;
        var comboFrame = UiTheme.ComboFrame(combo);
        comboFrame.Dock = DockStyle.Top;
        content.Controls.Add(comboFrame);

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
        tabs.SelectedTab = Page("Tasks & milestones");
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

    private static Label VisualProjectLabel(string text, float size, bool strong = false, Color? color = null) => new()
    {
        Text = text,
        AutoSize = true,
        MaximumSize = new Size(680, 0),
        Margin = new Padding(0, 0, 0, 6),
        Font = UiTheme.Body(size, strong ? FontStyle.Bold : FontStyle.Regular),
        ForeColor = color ?? (strong ? UiTheme.Navy : UiTheme.Muted),
        BackColor = Color.Transparent,
        AccessibleName = text
    };

    private static Button VisualProjectButton(string text, Func<Task> handler, ButtonVariant variant = ButtonVariant.Secondary, string? icon = null)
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

    private static Panel VisualProjectMetric(string label, int value, string subtitle, Color accent, bool rightGap)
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
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 36));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 20));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        layout.Controls.Add(new Label
        {
            Text = label.ToUpperInvariant(),
            Dock = DockStyle.Fill,
            Font = UiTheme.Mono(7.8f, FontStyle.Bold),
            ForeColor = p.TextMuted,
            BackColor = p.Surface,
            TextAlign = ContentAlignment.MiddleLeft
        }, 0, 0);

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

        layout.Controls.Add(new Label
        {
            Text = value.ToString(CultureInfo.InvariantCulture),
            Dock = DockStyle.Fill,
            Font = UiTheme.Heading(21f),
            ForeColor = p.TextPrimary,
            BackColor = p.Surface,
            TextAlign = ContentAlignment.MiddleLeft
        }, 0, 1);

        layout.Controls.Add(new Label
        {
            Text = subtitle,
            Dock = DockStyle.Fill,
            Font = UiTheme.Caption(8f),
            ForeColor = p.TextSecondary,
            BackColor = p.Surface,
            TextAlign = ContentAlignment.MiddleLeft
        }, 0, 2);
        layout.SetColumnSpan(layout.GetControlFromPosition(0, 2)!, 2);

        panel.Controls.Add(layout);
        return panel;
    }

    private static Panel VisualProjectListCard(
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
        head.Controls.Add(new Label
        {
            Text = heading,
            Dock = DockStyle.Fill,
            Font = UiTheme.Heading(12.5f),
            ForeColor = p.TextPrimary,
            BackColor = p.Surface,
            TextAlign = ContentAlignment.MiddleLeft
        }, 0, 0);
        if (headerActionText is not null && headerAction is not null)
        {
            var btn = new ModernButton
            {
                Text = headerActionText,
                Variant = ButtonVariant.Ghost,
                Compact = true,
                Margin = Padding.Empty
            };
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
            list.Controls.Add(new Label
            {
                Text = empty,
                AutoSize = true,
                MaximumSize = new Size(460, 0),
                ForeColor = p.TextMuted,
                BackColor = p.Surface,
                Font = UiTheme.Body(9.5f),
                Margin = new Padding(0, 12, 0, 0)
            });
        }
        else
        {
            foreach (var row in rows)
            {
                var itemCard = new RoundedPanel
                {
                    Height = 52,
                    Width = 420,
                    CornerRadius = 8,
                    FillColor = p.SurfaceElevated,
                    BackColor = p.SurfaceElevated,
                    BorderColor = p.Border,
                    AccentStripeColor = row.Color,
                    Padding = new Padding(14, 7, 10, 6),
                    Margin = new Padding(0, 0, 0, 8)
                };
                itemCard.Controls.Add(new Label
                {
                    Text = row.Meta,
                    Dock = DockStyle.Bottom,
                    Height = 16,
                    AutoEllipsis = true,
                    Font = UiTheme.Caption(8f),
                    ForeColor = p.TextMuted,
                    BackColor = p.SurfaceElevated
                });
                itemCard.Controls.Add(new Label
                {
                    Text = row.Title,
                    Dock = DockStyle.Top,
                    Height = 20,
                    AutoEllipsis = true,
                    Font = UiTheme.Body(9.5f, FontStyle.Bold),
                    ForeColor = p.TextPrimary,
                    BackColor = p.SurfaceElevated
                });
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
