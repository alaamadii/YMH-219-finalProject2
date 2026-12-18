using System.ComponentModel;
using System.Drawing;
using DevExpress.Utils;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using ProjectBrain.Application.AI;
using ProjectBrain.Desktop.Ui.Controls;
using ProjectBrain.Domain.Projects;

namespace ProjectBrain.Desktop.Ui;

internal sealed record ProjectIntelligenceSelection(
    ProjectIntelligenceReport Report,
    IReadOnlyList<ExtractedMilestoneItem> SelectedMilestones,
    IReadOnlyList<ExtractedTaskItem> SelectedTasks,
    IReadOnlyList<ExtractedDecisionItem> SelectedDecisions,
    bool UpdateProjectPurpose,
    bool UpdateDevelopmentPhase,
    bool SaveSummaryNote);

/// <summary>
/// DevExpress XtraForm displaying AI + Deep Scan project intelligence (project purpose, summary,
/// detected tech stack &amp; Git state, recommended phase, and categorized checkable GridControls for
/// Milestones, Next, Current, Completed, Blocked tasks, and Decisions) for one-click SQLite sync.
/// </summary>
internal sealed class ProjectIntelligenceDialog : XtraForm
{
    private readonly Func<string?, bool, Task<ProjectIntelligenceReport>> runAnalysisAsync;
    private readonly ComboBoxEdit modelSelector;
    private readonly DevExpressButton analyzeAiButton;
    private readonly DevExpressButton deepScanButton;
    private readonly LabelControl providerBadgeLabel;
    private readonly MarqueeProgressBarControl aiProgressBar;
    private readonly LabelControl noticeLabel;
    private readonly TextEdit purposeEditor;
    private readonly CheckEdit updatePurposeCheck;
    private readonly MemoEdit summaryEditor;
    private readonly CheckEdit updatePhaseCheck;
    private readonly CheckEdit saveSummaryCheck;
    private readonly FlowLayoutPanel badgesFlow;
    private readonly PanelControl tabsHost;
    private readonly DevExpressButton applyButton;

    private ProjectIntelligenceReport currentReport;
    private readonly List<MilestoneRowModel> milestoneRows = [];
    private readonly List<TaskRowModel> taskRows = [];
    private readonly List<DecisionRowModel> decisionRows = [];
    private readonly List<GridControl> activeGrids = [];
    private readonly ProjectDevelopmentPhase currentProjectPhase;
    private readonly bool currentDescriptionEmpty;

    public ProjectIntelligenceDialog(
        string projectName,
        string currentDescription,
        ProjectDevelopmentPhase currentPhase,
        ProjectIntelligenceReport initialReport,
        IReadOnlyList<string> installedModels,
        string? preferredModel,
        Func<string?, bool, Task<ProjectIntelligenceReport>> runAnalysisAsync)
    {
        this.runAnalysisAsync = runAnalysisAsync;
        currentProjectPhase = currentPhase;
        currentDescriptionEmpty = string.IsNullOrWhiteSpace(currentDescription);
        currentReport = initialReport;

        var p = UiTheme.Current;
        Text = $"Smart Project Intelligence — {projectName}";
        StartPosition = FormStartPosition.CenterParent;
        Size = new Size(1080, 790);
        MinimumSize = new Size(880, 640);
        Font = UiTheme.Body();
        AutoScaleMode = AutoScaleMode.Dpi;
        BackColor = p.Canvas;
        ForeColor = p.TextPrimary;
        Icon = UiTheme.AppIcon();
        HandleCreated += (_, _) => UiTheme.ApplyWindowChrome(this);

        // 1. Header bar
        var header = new PanelControl
        {
            Dock = DockStyle.Top,
            Height = 92,
            BorderStyle = BorderStyles.NoBorder,
            Padding = new Padding(22, 12, 22, 10)
        };
        header.Appearance.BackColor = p.Header;
        header.Appearance.Options.UseBackColor = true;
        header.BackColor = p.Header;
        header.Paint += (_, e) =>
        {
            using var pen = new Pen(p.Border, 1f);
            e.Graphics.DrawLine(pen, 0, header.Height - 1, header.Width, header.Height - 1);
        };

        var headerGrid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = p.Header,
            Margin = Padding.Empty
        };
        headerGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        headerGrid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        var titleStack = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            BackColor = p.Header,
            Margin = Padding.Empty
        };
        var titleLbl = new LabelControl { Text = $"Project Intelligence: {projectName}", UseMnemonic = false };
        titleLbl.Appearance.Font = UiTheme.Heading(14.5f);
        titleLbl.Appearance.ForeColor = p.TextPrimary;
        titleLbl.Appearance.TextOptions.HotkeyPrefix = HKeyPrefix.None;
        titleLbl.Appearance.Options.UseFont = true;
        titleLbl.Appearance.Options.UseForeColor = true;
        titleLbl.Appearance.Options.UseTextOptions = true;

        providerBadgeLabel = new LabelControl { Text = string.Empty, UseMnemonic = false, Margin = new Padding(0, 4, 0, 0) };
        providerBadgeLabel.Appearance.Font = UiTheme.Caption(8.5f);
        providerBadgeLabel.Appearance.ForeColor = p.TextSecondary;
        providerBadgeLabel.Appearance.TextOptions.HotkeyPrefix = HKeyPrefix.None;
        providerBadgeLabel.Appearance.Options.UseFont = true;
        providerBadgeLabel.Appearance.Options.UseForeColor = true;
        providerBadgeLabel.Appearance.Options.UseTextOptions = true;

        titleStack.Controls.Add(titleLbl);
        titleStack.Controls.Add(providerBadgeLabel);
        headerGrid.Controls.Add(titleStack, 0, 0);

        // Right controls: Model picker + Re-analyze with Ollama + Deep Scan only
        var controlsFlow = new FlowLayoutPanel
        {
            AutoSize = true,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            BackColor = p.Header,
            Padding = new Padding(0, 12, 0, 0),
            Margin = Padding.Empty
        };

        modelSelector = UiTheme.ComboBox("Local Ollama model", dropDownWidth: 260);
        modelSelector.Width = 210;
        modelSelector.Margin = new Padding(0, 0, 8, 0);
        foreach (var m in installedModels)
            modelSelector.Properties.Items.Add(m);
        if (modelSelector.Properties.Items.Count == 0)
            modelSelector.Properties.Items.Add(initialReport.Model is "deterministic" ? "qwen2.5-coder:1.5b" : initialReport.Model);

        var chosen = !string.IsNullOrWhiteSpace(preferredModel) && modelSelector.Properties.Items.Contains(preferredModel)
            ? preferredModel
            : modelSelector.Properties.Items[0];
        modelSelector.SelectedItem = chosen;
        controlsFlow.Controls.Add(modelSelector);

        analyzeAiButton = UiTheme.Button("Enhance with Ollama", ButtonVariant.Ai, "Ollama", compact: true);
        analyzeAiButton.Margin = new Padding(0, 0, 8, 0);
        analyzeAiButton.Click += async (_, _) => await ReRunAnalysisAsync(useAi: true);
        controlsFlow.Controls.Add(analyzeAiButton);

        deepScanButton = UiTheme.Button("Refresh scan", ButtonVariant.Secondary, "Refresh", compact: true);
        deepScanButton.Margin = Padding.Empty;
        deepScanButton.Click += async (_, _) => await ReRunAnalysisAsync(useAi: false);
        controlsFlow.Controls.Add(deepScanButton);

        headerGrid.Controls.Add(controlsFlow, 1, 0);
        header.Controls.Add(headerGrid);

        // 2. Main content layout
        var body = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            Padding = new Padding(20, 10, 20, 10),
            BackColor = p.Canvas
        };
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        body.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        body.RowStyles.Add(new RowStyle(SizeType.Absolute, 210));
        body.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        // 2a. Tech stack + Git + AI notice strip
        var metaStack = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            BackColor = p.Canvas,
            Margin = new Padding(0, 0, 0, 8)
        };
        badgesFlow = new FlowLayoutPanel
        {
            AutoSize = true,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = true,
            BackColor = p.Canvas,
            Margin = Padding.Empty
        };
        noticeLabel = new LabelControl
        {
            AutoSizeMode = LabelAutoSizeMode.Vertical,
            Width = 980,
            UseMnemonic = false,
            Visible = false,
            Margin = new Padding(0, 4, 0, 0)
        };
        noticeLabel.Appearance.Font = UiTheme.Caption(8.5f, FontStyle.Bold);
        noticeLabel.Appearance.ForeColor = p.Warning;
        noticeLabel.Appearance.TextOptions.HotkeyPrefix = HKeyPrefix.None;
        noticeLabel.Appearance.Options.UseFont = true;
        noticeLabel.Appearance.Options.UseForeColor = true;
        noticeLabel.Appearance.Options.UseTextOptions = true;
        aiProgressBar = UiTheme.Controls.CreateMarqueeProgressBar();
        aiProgressBar.Width = 980;
        aiProgressBar.Height = 6;
        aiProgressBar.Margin = new Padding(0, 4, 0, 4);
        aiProgressBar.Visible = false;

        metaStack.Controls.Add(badgesFlow);
        metaStack.Controls.Add(aiProgressBar);
        metaStack.Controls.Add(noticeLabel);
        body.Controls.Add(metaStack, 0, 0);

        // 2b. Purpose, Executive Summary & Recommended Phase card
        var summaryCard = UiTheme.Card(new Padding(14, 10, 14, 10), accentStripe: p.AiAccent);
        summaryCard.Dock = DockStyle.Fill;
        summaryCard.Margin = new Padding(0, 0, 0, 10);

        var summaryGrid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 5,
            BackColor = p.Surface,
            Margin = Padding.Empty
        };
        summaryGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        summaryGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, 24));
        summaryGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
        summaryGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, 20));
        summaryGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        summaryGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, 26));

        updatePurposeCheck = new CheckEdit
        {
            Dock = DockStyle.Fill,
            Text = "Update project purpose / description (populates Overview & Project Brief)",
            Checked = currentDescriptionEmpty,
            AccessibleName = "Update project purpose"
        };
        updatePurposeCheck.Properties.Appearance.ForeColor = p.TextPrimary;
        updatePurposeCheck.Properties.Appearance.Font = UiTheme.Body(8.8f, FontStyle.Bold);
        updatePurposeCheck.Properties.Appearance.Options.UseForeColor = true;
        updatePurposeCheck.Properties.Appearance.Options.UseFont = true;
        summaryGrid.Controls.Add(updatePurposeCheck, 0, 0);

        purposeEditor = UiTheme.TextInput(placeholder: "Concise project purpose...");
        purposeEditor.Dock = DockStyle.Fill;
        purposeEditor.Margin = new Padding(0, 2, 0, 4);
        purposeEditor.AccessibleName = "Project purpose";
        summaryGrid.Controls.Add(purposeEditor, 0, 1);

        var sumTitle = new LabelControl { Text = "EXECUTIVE PROJECT STATUS (EDITABLE)", UseMnemonic = false };
        sumTitle.Appearance.Font = UiTheme.Mono(7.8f, FontStyle.Bold);
        sumTitle.Appearance.ForeColor = p.AiAccent;
        sumTitle.Appearance.Options.UseFont = true;
        sumTitle.Appearance.Options.UseForeColor = true;
        summaryGrid.Controls.Add(sumTitle, 0, 2);

        summaryEditor = UiTheme.MemoInput(readOnly: false, monospace: false);
        summaryEditor.Dock = DockStyle.Fill;
        summaryEditor.Margin = new Padding(0, 2, 0, 4);
        summaryEditor.AccessibleName = "Executive project status summary";
        summaryGrid.Controls.Add(summaryEditor, 0, 3);

        updatePhaseCheck = new CheckEdit
        {
            Dock = DockStyle.Fill,
            AccessibleName = "Update project development phase"
        };
        updatePhaseCheck.Properties.Appearance.ForeColor = p.TextPrimary;
        updatePhaseCheck.Properties.Appearance.Font = UiTheme.Body(9f, FontStyle.Bold);
        updatePhaseCheck.Properties.Appearance.Options.UseForeColor = true;
        updatePhaseCheck.Properties.Appearance.Options.UseFont = true;
        summaryGrid.Controls.Add(updatePhaseCheck, 0, 4);

        summaryCard.Controls.Add(summaryGrid);
        body.Controls.Add(summaryCard, 0, 1);

        // 2c. Categorized DevExpress XtraTabControl + Checkable GridControls
        tabsHost = new PanelControl { Dock = DockStyle.Fill, BorderStyle = BorderStyles.NoBorder };
        tabsHost.Appearance.BackColor = p.Canvas;
        tabsHost.Appearance.Options.UseBackColor = true;
        tabsHost.BackColor = p.Canvas;
        body.Controls.Add(tabsHost, 0, 2);

        // 3. Footer bar
        var footer = new PanelControl
        {
            Dock = DockStyle.Bottom,
            Height = 64,
            BorderStyle = BorderStyles.NoBorder,
            Padding = new Padding(20, 12, 20, 10)
        };
        footer.Appearance.BackColor = p.Header;
        footer.Appearance.Options.UseBackColor = true;
        footer.BackColor = p.Header;
        footer.Paint += (_, e) =>
        {
            using var pen = new Pen(p.Border, 1f);
            e.Graphics.DrawLine(pen, 0, 0, footer.Width, 0);
        };

        var footerGrid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = p.Header,
            Margin = Padding.Empty
        };
        footerGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        footerGrid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        var leftFooter = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            BackColor = p.Header,
            Padding = new Padding(0, 6, 0, 0)
        };
        saveSummaryCheck = new CheckEdit
        {
            Text = "Save architecture & status summary note",
            Checked = true,
            Margin = new Padding(0, 0, 16, 0)
        };
        saveSummaryCheck.Properties.AutoWidth = true;
        saveSummaryCheck.Properties.Appearance.ForeColor = p.TextSecondary;
        saveSummaryCheck.Properties.Appearance.Font = UiTheme.Body(9f);
        saveSummaryCheck.Properties.Appearance.Options.UseForeColor = true;
        saveSummaryCheck.Properties.Appearance.Options.UseFont = true;
        leftFooter.Controls.Add(saveSummaryCheck);

        var selectAllNew = UiTheme.Button("Select all new", ButtonVariant.Ghost, compact: true);
        selectAllNew.Margin = new Padding(0, -4, 6, 0);
        selectAllNew.Click += (_, _) => SetAllSelection(onlyUntracked: true);
        leftFooter.Controls.Add(selectAllNew);

        var clearAll = UiTheme.Button("Clear", ButtonVariant.Ghost, compact: true);
        clearAll.Margin = new Padding(0, -4, 0, 0);
        clearAll.Click += (_, _) => SetAllSelection(onlyUntracked: false, selectValue: false);
        leftFooter.Controls.Add(clearAll);

        footerGrid.Controls.Add(leftFooter, 0, 0);

        var rightFooter = new FlowLayoutPanel
        {
            AutoSize = true,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            BackColor = p.Header,
            Margin = Padding.Empty
        };
        applyButton = UiTheme.Button("Apply selected to project", ButtonVariant.Primary, "Check");
        applyButton.DialogResult = DialogResult.OK;
        applyButton.Margin = Padding.Empty;
        var cancel = UiTheme.Button("Close", ButtonVariant.Secondary);
        cancel.DialogResult = DialogResult.Cancel;
        cancel.Margin = new Padding(0, 0, 8, 0);
        rightFooter.Controls.Add(applyButton);
        rightFooter.Controls.Add(cancel);
        footerGrid.Controls.Add(rightFooter, 1, 0);
        footer.Controls.Add(footerGrid);

        AcceptButton = applyButton;
        CancelButton = cancel;
        Controls.Add(body);
        Controls.Add(footer);
        Controls.Add(header);

        BindReport(initialReport);
    }

    public string? SelectedModel => modelSelector.SelectedItem?.ToString();

    public ProjectIntelligenceSelection BuildSelection()
    {
        foreach (var grid in activeGrids)
        {
            if (grid.MainView is GridView view)
            {
                view.CloseEditor();
                view.UpdateCurrentRow();
            }
        }

        var updatedReport = currentReport with
        {
            ProjectPurpose = purposeEditor.Text.Trim(),
            ExecutiveSummary = summaryEditor.Text.Trim()
        };
        var selectedMilestones = milestoneRows.Where(r => r.Apply).Select(r => r.Item).ToArray();
        var selectedTasks = taskRows.Where(r => r.Apply).Select(r => r.Item).ToArray();
        var selectedDecisions = decisionRows.Where(r => r.Apply).Select(r => r.Item).ToArray();

        return new ProjectIntelligenceSelection(
            updatedReport,
            selectedMilestones,
            selectedTasks,
            selectedDecisions,
            updatePurposeCheck.Checked && !string.IsNullOrWhiteSpace(updatedReport.ProjectPurpose),
            updatePhaseCheck.Checked,
            saveSummaryCheck.Checked);
    }

    private async Task ReRunAnalysisAsync(bool useAi)
    {
        UseWaitCursor = true;
        analyzeAiButton.Enabled = false;
        deepScanButton.Enabled = false;
        applyButton.Enabled = false;
        aiProgressBar.Visible = true;
        providerBadgeLabel.Text = useAi
            ? $"Running structured local Ollama analysis ({SelectedModel ?? "auto"}) — this may take 10-30s on CPU..."
            : "Refreshing deterministic Deep Scan (Git + Code Modules + Markdown)...";
        try
        {
            var report = await runAnalysisAsync(SelectedModel, useAi);
            if (!IsDisposed) BindReport(report);
        }
        catch (Exception ex)
        {
            if (!IsDisposed)
                XtraMessageBox.Show(this, ex.Message, "Project Intelligence", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        finally
        {
            if (!IsDisposed)
            {
                UseWaitCursor = false;
                aiProgressBar.Visible = false;
                analyzeAiButton.Enabled = true;
                deepScanButton.Enabled = true;
                applyButton.Enabled = true;
            }
        }
    }

    private void SetAllSelection(bool onlyUntracked, bool selectValue = true)
    {
        foreach (var row in milestoneRows)
            row.Apply = onlyUntracked ? !row.Item.AlreadyTracked : selectValue;
        foreach (var row in taskRows)
            row.Apply = onlyUntracked ? !row.Item.AlreadyTracked : selectValue;
        foreach (var row in decisionRows)
            row.Apply = selectValue;
        foreach (var grid in activeGrids)
            grid.RefreshDataSource();
    }

    private void BindReport(ProjectIntelligenceReport report)
    {
        currentReport = report;
        var p = UiTheme.Current;

        providerBadgeLabel.Text = $"Source: {report.Provider} ({report.Model})   ·   {report.Milestones.Count} milestones   ·   {report.Tasks.Count} tasks   ·   {report.Decisions.Count} decisions";
        purposeEditor.Text = report.ProjectPurpose;
        purposeEditor.SelectionStart = 0;
        purposeEditor.SelectionLength = 0;

        summaryEditor.Text = report.ExecutiveSummary;
        summaryEditor.SelectionStart = 0;
        summaryEditor.SelectionLength = 0;

        badgesFlow.Controls.Clear();
        if (report.Git.IsGitRepository)
        {
            badgesFlow.Controls.Add(UiTheme.Badge($"git: {report.Git.Branch}", p.InfoSoft, p.Info, showDot: true));
            if (report.Git.PendingChangeCount > 0)
                badgesFlow.Controls.Add(UiTheme.Badge($"{report.Git.PendingChangeCount} uncommitted", p.WarningSoft, p.Warning, showDot: true));
            if (report.Git.RecentCommits.Count > 0)
                badgesFlow.Controls.Add(UiTheme.Badge($"{report.Git.RecentCommits.Count} commits", p.SuccessSoft, p.Success));
        }
        foreach (var tech in report.TechStack.Take(6))
            badgesFlow.Controls.Add(UiTheme.Badge(tech, p.SurfaceElevated, p.TextSecondary));

        if (!string.IsNullOrWhiteSpace(report.AiNotice))
        {
            noticeLabel.Text = report.AiNotice;
            noticeLabel.Visible = true;
        }
        else
        {
            noticeLabel.Visible = false;
        }

        var phaseDiffers = report.RecommendedPhase != ProjectDevelopmentPhase.Unknown &&
            report.RecommendedPhase != currentProjectPhase;
        updatePhaseCheck.Text = phaseDiffers
            ? $"Update development phase: {currentProjectPhase} → {report.RecommendedPhase}  ({report.PhaseReason})"
            : $"Detected development phase: {report.RecommendedPhase}  ({report.PhaseReason})";
        updatePhaseCheck.Checked = phaseDiffers;
        updatePhaseCheck.Enabled = phaseDiffers;

        milestoneRows.Clear();
        foreach (var ms in report.Milestones)
            milestoneRows.Add(new MilestoneRowModel(ms));

        taskRows.Clear();
        foreach (var item in report.Tasks)
            taskRows.Add(new TaskRowModel(item));

        decisionRows.Clear();
        foreach (var dec in report.Decisions)
            decisionRows.Add(new DecisionRowModel(dec));

        tabsHost.SuspendLayout();
        try
        {
            foreach (Control old in tabsHost.Controls.Cast<Control>().ToArray())
            {
                tabsHost.Controls.Remove(old);
                old.Dispose();
            }
            activeGrids.Clear();

            var subTabs = UiTheme.SubTabs();
            subTabs.Dock = DockStyle.Fill;

            AddMilestoneTab(subTabs);
            AddTaskTab(subTabs, "Next tasks", IntelligenceTaskCategory.Next);
            AddTaskTab(subTabs, "Current", IntelligenceTaskCategory.Current);
            AddTaskTab(subTabs, "Done", IntelligenceTaskCategory.Completed);
            AddTaskTab(subTabs, "Blocked", IntelligenceTaskCategory.Blocked);
            AddDecisionTab(subTabs);

            // Focus Next tasks by default if available, otherwise Milestones
            subTabs.SelectTab(taskRows.Any(t => t.Item.Category == IntelligenceTaskCategory.Next) ? 1 : 0);
            tabsHost.Controls.Add(subTabs);
        }
        finally
        {
            tabsHost.ResumeLayout();
        }
    }

    private void AddMilestoneTab(DevExpressSubTabs subTabs)
    {
        var items = new BindingList<MilestoneRowModel>(milestoneRows.ToList());
        var grid = CreateSelectableGrid(items);
        activeGrids.Add(grid);
        subTabs.AddTab($"Milestones ({items.Count})", grid, new Padding(0));
    }

    private void AddTaskTab(DevExpressSubTabs subTabs, string label, IntelligenceTaskCategory category)
    {
        var items = new BindingList<TaskRowModel>(taskRows.Where(r => r.Item.Category == category).ToList());
        var grid = CreateSelectableGrid(items);
        activeGrids.Add(grid);
        subTabs.AddTab($"{label} ({items.Count})", grid, new Padding(0));
    }

    private void AddDecisionTab(DevExpressSubTabs subTabs)
    {
        var items = new BindingList<DecisionRowModel>(decisionRows.ToList());
        var grid = CreateSelectableGrid(items);
        activeGrids.Add(grid);
        subTabs.AddTab($"Decisions ({items.Count})", grid, new Padding(0));
    }

    private static GridControl CreateSelectableGrid(object dataSource)
    {
        var grid = UiTheme.Grid();
        grid.BindingContext = new BindingContext();
        grid.DataSource = dataSource;
        grid.ForceInitialize();
        var view = (GridView)grid.MainView;
        view.PopulateColumns();
        view.OptionsBehavior.Editable = true;
        view.OptionsBehavior.ReadOnly = false;
        view.OptionsBehavior.EditorShowMode = EditorShowMode.MouseDown;

        foreach (DevExpress.XtraGrid.Columns.GridColumn col in view.Columns)
        {
            if (col.FieldName == "Apply")
            {
                col.Caption = "Sync";
                col.OptionsColumn.AllowEdit = true;
                col.OptionsColumn.ReadOnly = false;
                col.MaxWidth = 64;
                col.MinWidth = 54;
                col.Width = 58;
            }
            else if (col.FieldName == "Item")
            {
                col.Visible = false;
            }
            else
            {
                col.OptionsColumn.AllowEdit = false;
                col.OptionsColumn.ReadOnly = true;
                if (col.FieldName is "Priority" or "Status") { col.Width = 84; col.MaxWidth = 96; }
                else if (col.FieldName == "Tracking") { col.Width = 110; col.MaxWidth = 124; }
                else if (col.FieldName == "Milestone") { col.Width = 150; }
                else if (col.FieldName == "Source") { col.Width = 160; }
                else if (col.FieldName == "Title") { col.Width = 280; }
            }
        }

        return grid;
    }

    private sealed class MilestoneRowModel
    {
        public MilestoneRowModel(ExtractedMilestoneItem item)
        {
            Item = item;
            Apply = item.SelectedByDefault;
        }

        public bool Apply { get; set; }
        public string Title => Item.Title;
        public string Status => Item.Status.ToString();
        public string Tracking => Item.AlreadyTracked ? "Already tracked" : "New";
        public string Source => Item.Source;
        public string Description => Item.Description;
        public ExtractedMilestoneItem Item { get; }
    }

    private sealed class TaskRowModel
    {
        public TaskRowModel(ExtractedTaskItem item)
        {
            Item = item;
            Apply = item.SelectedByDefault;
        }

        public bool Apply { get; set; }
        public string Title => Item.Title;
        public string Priority => Item.Priority.ToString();
        public string Milestone => Item.MilestoneTitle ?? "—";
        public string Tracking => Item.AlreadyTracked ? "Already tracked" : "New";
        public string Source => Item.Source;
        public string Details => Item.Description;
        public ExtractedTaskItem Item { get; }
    }

    private sealed class DecisionRowModel
    {
        public DecisionRowModel(ExtractedDecisionItem item)
        {
            Item = item;
            Apply = item.SelectedByDefault;
        }

        public bool Apply { get; set; }
        public string Title => Item.Title;
        public string Rationale => Item.Rationale;
        public string Source => Item.Source;
        public ExtractedDecisionItem Item { get; }
    }
}
