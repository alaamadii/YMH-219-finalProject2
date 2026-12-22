using System.ComponentModel;
using System.Drawing;
using DevExpress.Utils;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using ProjectBrain.Application.AI;
using ProjectBrain.Application.Folders;
using ProjectBrain.Desktop.Ui.Controls;
using ProjectBrain.Domain.Projects;

namespace ProjectBrain.Desktop.Ui;

internal sealed record ProjectIntelligenceSelection(
    ProjectIntelligenceReport Report,
    IReadOnlyList<ExtractedMilestoneItem> SelectedMilestones,
    IReadOnlyList<ExtractedTaskItem> SelectedTasks,
    IReadOnlyList<ExtractedDecisionItem> SelectedDecisions,
    IReadOnlyList<ExtractedKnowledgeItem> SelectedKnowledgeNotes,
    bool UpdateProjectPurpose,
    bool UpdateDevelopmentPhase,
    bool SaveSummaryNote);

/// <summary>
/// DevExpress XtraForm displaying token-budgeted AI + Deep Scan project intelligence (project purpose,
/// summary, Documentation Health audit &amp; missing-doc warnings, detected tech stack &amp; Git state,
/// recommended phase, categorized checkable GridControls for Milestones, Tasks, Decisions, and
/// Knowledge notes, plus 1-click handoff to AI Code Prompt generation).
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
    private readonly PanelControl docWarningCard;
    private readonly LabelControl docWarningText;
    private readonly DevExpressButton copyDocPromptButton;
    private readonly TextEdit purposeEditor;
    private readonly CheckEdit updatePurposeCheck;
    private readonly MemoEdit summaryEditor;
    private readonly CheckEdit updatePhaseCheck;
    private readonly CheckEdit saveSummaryCheck;
    private readonly FlowLayoutPanel badgesFlow;
    private readonly PanelControl tabsHost;
    private readonly LabelControl detailTitleLabel;
    private readonly LabelControl detailBodyLabel;
    private readonly DevExpressButton codePromptButton;
    private readonly DevExpressButton applyButton;

    private ProjectIntelligenceReport currentReport;
    private readonly List<MilestoneRowModel> milestoneRows = [];
    private readonly List<TaskRowModel> taskRows = [];
    private readonly List<DecisionRowModel> decisionRows = [];
    private readonly List<KnowledgeRowModel> knowledgeRows = [];
    private readonly List<GridControl> activeGrids = [];
    private readonly ProjectDevelopmentPhase currentProjectPhase;
    private readonly bool currentDescriptionEmpty;
    private TaskRowModel? focusedTaskRow;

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
        Size = new Size(1180, 860);
        MinimumSize = new Size(940, 680);
        Font = UiTheme.Body();
        AutoScaleMode = AutoScaleMode.Dpi;
        BackColor = p.Canvas;
        ForeColor = p.TextPrimary;
        Icon = UiTheme.AppIcon();
        HandleCreated += (_, _) => UiTheme.ApplyWindowChrome(this);

        // 1. Header bar — 2 rows so the status line spans the full width and never collides with controls
        var header = new PanelControl
        {
            Dock = DockStyle.Top,
            Height = 94,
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
            RowCount = 2,
            BackColor = p.Header,
            Margin = Padding.Empty
        };
        headerGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        headerGrid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        headerGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        headerGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));

        var titleLbl = new LabelControl
        {
            Text = $"Project Intelligence: {projectName}",
            AutoSizeMode = LabelAutoSizeMode.None,
            Dock = DockStyle.Fill,
            UseMnemonic = false,
            Margin = new Padding(0, 0, 14, 0)
        };
        titleLbl.Appearance.Font = UiTheme.Heading(14.5f);
        titleLbl.Appearance.ForeColor = p.TextPrimary;
        titleLbl.Appearance.TextOptions.HotkeyPrefix = HKeyPrefix.None;
        titleLbl.Appearance.TextOptions.VAlignment = VertAlignment.Center;
        titleLbl.Appearance.TextOptions.Trimming = Trimming.EllipsisCharacter;
        titleLbl.Appearance.Options.UseFont = true;
        titleLbl.Appearance.Options.UseForeColor = true;
        titleLbl.Appearance.Options.UseTextOptions = true;
        headerGrid.Controls.Add(titleLbl, 0, 0);

        var controlsGrid = new TableLayoutPanel
        {
            AutoSize = true,
            ColumnCount = 3,
            RowCount = 1,
            BackColor = p.Header,
            Anchor = AnchorStyles.Right,
            Margin = Padding.Empty
        };
        controlsGrid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        controlsGrid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        controlsGrid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        modelSelector = UiTheme.ComboBox("Local Ollama model", dropDownWidth: 280);
        modelSelector.Width = 240;
        modelSelector.Properties.AutoHeight = false;
        modelSelector.Height = 36;
        modelSelector.Anchor = AnchorStyles.Left;
        modelSelector.Margin = new Padding(0, 0, 8, 0);
        foreach (var m in installedModels)
            modelSelector.Properties.Items.Add(m);
        if (modelSelector.Properties.Items.Count == 0)
            modelSelector.Properties.Items.Add(initialReport.Model is "deterministic" ? "qwen2.5-coder:1.5b" : initialReport.Model);

        var chosen = !string.IsNullOrWhiteSpace(preferredModel) && modelSelector.Properties.Items.Contains(preferredModel)
            ? preferredModel
            : modelSelector.Properties.Items[0];
        modelSelector.SelectedItem = chosen;
        controlsGrid.Controls.Add(modelSelector, 0, 0);

        analyzeAiButton = UiTheme.Button("Enhance with Ollama", ButtonVariant.Ai, "Ollama", compact: true);
        analyzeAiButton.Anchor = AnchorStyles.Left;
        analyzeAiButton.Margin = new Padding(0, 0, 8, 0);
        analyzeAiButton.Click += async (_, _) => await ReRunAnalysisAsync(useAi: true);
        controlsGrid.Controls.Add(analyzeAiButton, 1, 0);

        deepScanButton = UiTheme.Button("Refresh scan", ButtonVariant.Secondary, "Refresh", compact: true);
        deepScanButton.Anchor = AnchorStyles.Left;
        deepScanButton.Margin = Padding.Empty;
        deepScanButton.Click += async (_, _) => await ReRunAnalysisAsync(useAi: false);
        controlsGrid.Controls.Add(deepScanButton, 2, 0);

        headerGrid.Controls.Add(controlsGrid, 1, 0);

        providerBadgeLabel = new LabelControl
        {
            Text = string.Empty,
            AutoSizeMode = LabelAutoSizeMode.None,
            Dock = DockStyle.Fill,
            UseMnemonic = false,
            Margin = new Padding(0, 4, 0, 0)
        };
        providerBadgeLabel.Appearance.Font = UiTheme.Caption(8.8f);
        providerBadgeLabel.Appearance.ForeColor = p.TextSecondary;
        providerBadgeLabel.Appearance.TextOptions.HotkeyPrefix = HKeyPrefix.None;
        providerBadgeLabel.Appearance.TextOptions.VAlignment = VertAlignment.Center;
        providerBadgeLabel.Appearance.TextOptions.Trimming = Trimming.EllipsisCharacter;
        providerBadgeLabel.Appearance.Options.UseFont = true;
        providerBadgeLabel.Appearance.Options.UseForeColor = true;
        providerBadgeLabel.Appearance.Options.UseTextOptions = true;
        headerGrid.Controls.Add(providerBadgeLabel, 0, 1);
        headerGrid.SetColumnSpan(providerBadgeLabel, 2);

        header.Controls.Add(headerGrid);

        // 2. Main content layout
        // Keep the review grid usable on short screens while the actions stay pinned.
        var viewport = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = p.Canvas };
        var body = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            ColumnCount = 1,
            RowCount = 6,
            Padding = new Padding(18, 8, 18, 8),
            BackColor = p.Canvas
        };
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (var row = 0; row < 4; row++)
            body.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        body.RowStyles.Add(new RowStyle(SizeType.Absolute, 236));
        body.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        badgesFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = true,
            BackColor = p.Canvas,
            Margin = Padding.Empty
        };

        // Documentation Incomplete Warning Card
        docWarningCard = UiTheme.Card(new Padding(14, 8, 14, 8), accentStripe: p.Warning, elevated: true);
        docWarningCard.Dock = DockStyle.Fill;
        docWarningCard.Height = 58;
        docWarningCard.Margin = new Padding(0, 6, 0, 2);
        docWarningCard.Visible = false;

        var docWarnGrid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = p.SurfaceElevated,
            Margin = Padding.Empty
        };
        docWarnGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        docWarnGrid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        docWarningText = new LabelControl
        {
            AutoSizeMode = LabelAutoSizeMode.None,
            Dock = DockStyle.Fill,
            UseMnemonic = false,
            Margin = new Padding(0, 0, 12, 0)
        };
        docWarningText.Appearance.Font = UiTheme.Caption(8.6f, FontStyle.Bold);
        docWarningText.Appearance.ForeColor = p.Warning;
        docWarningText.Appearance.TextOptions.HotkeyPrefix = HKeyPrefix.None;
        docWarningText.Appearance.TextOptions.WordWrap = WordWrap.Wrap;
        docWarningText.Appearance.TextOptions.VAlignment = VertAlignment.Center;
        docWarningText.Appearance.Options.UseFont = true;
        docWarningText.Appearance.Options.UseForeColor = true;
        docWarningText.Appearance.Options.UseTextOptions = true;
        docWarnGrid.Controls.Add(docWarningText, 0, 0);

        noticeLabel = new LabelControl
        {
            AutoSizeMode = LabelAutoSizeMode.Vertical,
            Dock = DockStyle.Fill,
            UseMnemonic = false,
            Visible = false,
            Margin = new Padding(0, 4, 0, 0)
        };
        noticeLabel.Appearance.Font = UiTheme.Caption(8.5f, FontStyle.Bold);
        noticeLabel.Appearance.ForeColor = p.Info;
        noticeLabel.Appearance.TextOptions.HotkeyPrefix = HKeyPrefix.None;
        noticeLabel.Appearance.TextOptions.WordWrap = WordWrap.Wrap;
        noticeLabel.Appearance.Options.UseFont = true;
        noticeLabel.Appearance.Options.UseForeColor = true;
        noticeLabel.Appearance.Options.UseTextOptions = true;

        copyDocPromptButton = UiTheme.Button("Copy docs prompt", ButtonVariant.Secondary, "Copy", compact: true);
        copyDocPromptButton.Anchor = AnchorStyles.Right;
        copyDocPromptButton.Margin = Padding.Empty;
        copyDocPromptButton.Click += (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(currentReport.DocumentationHealth.DocCompletionPrompt)) return;
            Clipboard.SetText(currentReport.DocumentationHealth.DocCompletionPrompt);
            noticeLabel.Text = "Copied targeted doc-completion prompt to clipboard — paste it into Codex, Ollama, or ChatGPT to complete the missing docs/ files.";
            noticeLabel.Visible = true;
        };
        docWarnGrid.Controls.Add(copyDocPromptButton, 1, 0);
        docWarningCard.Controls.Add(docWarnGrid);

        aiProgressBar = UiTheme.Controls.CreateMarqueeProgressBar();
        aiProgressBar.Dock = DockStyle.Fill;
        aiProgressBar.Height = 6;
        aiProgressBar.Margin = new Padding(0, 6, 0, 2);
        aiProgressBar.Visible = false;

        body.Controls.Add(badgesFlow, 0, 0);
        body.Controls.Add(docWarningCard, 0, 1);
        body.Controls.Add(aiProgressBar, 0, 2);
        body.Controls.Add(noticeLabel, 0, 3);


        // 2b. Purpose, Executive Summary & Recommended Phase card
        var summaryCard = UiTheme.Card(new Padding(16, 10, 16, 10), accentStripe: p.AiAccent);
        summaryCard.Dock = DockStyle.Fill;
        summaryCard.Margin = new Padding(0, 6, 0, 8);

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
        summaryGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));
        summaryGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, 20));
        summaryGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        summaryGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, 26));

        updatePurposeCheck = CreateCleanCheckEdit(
            "Update project purpose",
            UiTheme.Body(9f, FontStyle.Bold),
            p.TextPrimary,
            "Update project purpose");
        updatePurposeCheck.Dock = DockStyle.Fill;
        updatePurposeCheck.Checked = currentDescriptionEmpty;
        summaryGrid.Controls.Add(updatePurposeCheck, 0, 0);

        purposeEditor = UiTheme.TextInput(placeholder: "Concise project purpose...");
        purposeEditor.Dock = DockStyle.Fill;
        purposeEditor.Properties.AutoHeight = false;
        purposeEditor.Margin = new Padding(0, 2, 0, 4);
        purposeEditor.AccessibleName = "Project purpose";
        summaryGrid.Controls.Add(purposeEditor, 0, 1);

        var sumTitle = new LabelControl
        {
            Text = "Project status",
            AutoSizeMode = LabelAutoSizeMode.None,
            Dock = DockStyle.Fill,
            UseMnemonic = false
        };
        sumTitle.Appearance.Font = UiTheme.Body(9f, FontStyle.Bold);
        sumTitle.Appearance.ForeColor = p.TextSecondary;
        sumTitle.Appearance.TextOptions.HotkeyPrefix = HKeyPrefix.None;
        sumTitle.Appearance.TextOptions.VAlignment = VertAlignment.Center;
        sumTitle.Appearance.Options.UseFont = true;
        sumTitle.Appearance.Options.UseForeColor = true;
        sumTitle.Appearance.Options.UseTextOptions = true;
        summaryGrid.Controls.Add(sumTitle, 0, 2);

        summaryEditor = UiTheme.MemoInput(readOnly: false, monospace: false);
        summaryEditor.Dock = DockStyle.Fill;
        summaryEditor.Margin = new Padding(0, 2, 0, 4);
        summaryEditor.AccessibleName = "Executive project status summary";
        summaryGrid.Controls.Add(summaryEditor, 0, 3);

        updatePhaseCheck = CreateCleanCheckEdit(
            string.Empty,
            UiTheme.Body(9f, FontStyle.Bold),
            p.TextPrimary,
            "Update project development phase");
        updatePhaseCheck.Dock = DockStyle.Fill;
        summaryGrid.Controls.Add(updatePhaseCheck, 0, 4);

        summaryCard.Controls.Add(summaryGrid);
        body.Controls.Add(summaryCard, 0, 4);

        // 2c. Categorized DevExpress XtraTabControl + Checkable GridControls + Selected item preview strip
        var tabsContainer = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = p.Canvas,
            Margin = Padding.Empty
        };
        tabsContainer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        tabsContainer.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        tabsContainer.RowStyles.Add(new RowStyle(SizeType.Absolute, 78));

        tabsHost = new PanelControl { Dock = DockStyle.Fill, BorderStyle = BorderStyles.NoBorder };
        tabsHost.Appearance.BackColor = p.Canvas;
        tabsHost.Appearance.Options.UseBackColor = true;
        tabsHost.BackColor = p.Canvas;
        tabsContainer.Controls.Add(tabsHost, 0, 0);

        var detailCard = UiTheme.Card(new Padding(14, 8, 14, 8), elevated: true);
        detailCard.Dock = DockStyle.Fill;
        detailCard.Margin = new Padding(0, 8, 0, 0);

        var detailOuter = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = p.SurfaceElevated,
            Margin = Padding.Empty
        };
        detailOuter.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        detailOuter.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        detailOuter.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var detailGrid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = p.SurfaceElevated,
            Margin = new Padding(0, 0, 12, 0)
        };
        detailGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        detailGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, 22));
        detailGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        detailTitleLabel = new LabelControl
        {
            Text = "Select any row above to inspect its full title, implementation hint, and source details.",
            AutoSizeMode = LabelAutoSizeMode.None,
            Dock = DockStyle.Fill,
            UseMnemonic = false
        };
        detailTitleLabel.Appearance.Font = UiTheme.Body(9f, FontStyle.Bold);
        detailTitleLabel.Appearance.ForeColor = p.TextPrimary;
        detailTitleLabel.Appearance.TextOptions.HotkeyPrefix = HKeyPrefix.None;
        detailTitleLabel.Appearance.TextOptions.VAlignment = VertAlignment.Center;
        detailTitleLabel.Appearance.TextOptions.Trimming = Trimming.EllipsisCharacter;
        detailTitleLabel.Appearance.Options.UseFont = true;
        detailTitleLabel.Appearance.Options.UseForeColor = true;
        detailTitleLabel.Appearance.Options.UseTextOptions = true;
        detailGrid.Controls.Add(detailTitleLabel, 0, 0);

        detailBodyLabel = new LabelControl
        {
            Text = string.Empty,
            AutoSizeMode = LabelAutoSizeMode.None,
            Dock = DockStyle.Fill,
            UseMnemonic = false
        };
        detailBodyLabel.Appearance.Font = UiTheme.Caption(8.5f);
        detailBodyLabel.Appearance.ForeColor = p.TextSecondary;
        detailBodyLabel.Appearance.TextOptions.HotkeyPrefix = HKeyPrefix.None;
        detailBodyLabel.Appearance.TextOptions.VAlignment = VertAlignment.Center;
        detailBodyLabel.Appearance.TextOptions.Trimming = Trimming.EllipsisCharacter;
        detailBodyLabel.Appearance.Options.UseFont = true;
        detailBodyLabel.Appearance.Options.UseForeColor = true;
        detailBodyLabel.Appearance.Options.UseTextOptions = true;
        detailGrid.Controls.Add(detailBodyLabel, 0, 1);

        detailOuter.Controls.Add(detailGrid, 0, 0);

        codePromptButton = UiTheme.Button("Generate code prompt", ButtonVariant.Ai, "Prompt", compact: true);
        codePromptButton.Anchor = AnchorStyles.Right;
        codePromptButton.Margin = Padding.Empty;
        codePromptButton.Visible = false;
        codePromptButton.Click += (_, _) =>
        {
            if (focusedTaskRow is null) return;
            RequestedCodePrompt = (focusedTaskRow.Title, focusedTaskRow.Item.ImplementationHint ?? focusedTaskRow.Details);
            DialogResult = DialogResult.Retry;
            Close();
        };
        detailOuter.Controls.Add(codePromptButton, 1, 0);

        detailCard.Controls.Add(detailOuter);
        tabsContainer.Controls.Add(detailCard, 0, 1);

        body.Controls.Add(tabsContainer, 0, 5);

        // 3. Footer bar
        var footer = new PanelControl
        {
            Dock = DockStyle.Bottom,
            Height = 60,
            BorderStyle = BorderStyles.NoBorder,
            Padding = new Padding(18, 9, 18, 9)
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
            ColumnCount = 6,
            RowCount = 1,
            BackColor = p.Header,
            Margin = Padding.Empty
        };
        footerGrid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        footerGrid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        footerGrid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        footerGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        footerGrid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        footerGrid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        saveSummaryCheck = CreateCleanCheckEdit(
            "Save summary note",
            UiTheme.Body(9f),
            p.TextSecondary,
            "Save architecture and status summary note");
        saveSummaryCheck.Properties.AutoWidth = true;
        saveSummaryCheck.Checked = true;
        saveSummaryCheck.Anchor = AnchorStyles.Left;
        saveSummaryCheck.Margin = new Padding(0, 0, 16, 0);
        footerGrid.Controls.Add(saveSummaryCheck, 0, 0);

        var selectAllNew = UiTheme.Button("Select all new", ButtonVariant.Ghost, compact: true);
        selectAllNew.Anchor = AnchorStyles.Left;
        selectAllNew.Margin = new Padding(0, 0, 8, 0);
        selectAllNew.Click += (_, _) => SetAllSelection(onlyUntracked: true);
        footerGrid.Controls.Add(selectAllNew, 1, 0);

        var clearAll = UiTheme.Button("Clear", ButtonVariant.Ghost, compact: true);
        clearAll.Anchor = AnchorStyles.Left;
        clearAll.Margin = Padding.Empty;
        clearAll.Click += (_, _) => SetAllSelection(onlyUntracked: false, selectValue: false);
        footerGrid.Controls.Add(clearAll, 2, 0);

        var cancel = UiTheme.Button("Close", ButtonVariant.Secondary);
        cancel.DialogResult = DialogResult.Cancel;
        cancel.Anchor = AnchorStyles.Right;
        cancel.Margin = new Padding(0, 0, 8, 0);
        footerGrid.Controls.Add(cancel, 4, 0);

        applyButton = UiTheme.Button("Apply selected", ButtonVariant.Primary, "Check");
        applyButton.DialogResult = DialogResult.OK;
        applyButton.Anchor = AnchorStyles.Right;
        applyButton.Margin = Padding.Empty;
        footerGrid.Controls.Add(applyButton, 5, 0);

        footer.Controls.Add(footerGrid);

        AcceptButton = applyButton;
        CancelButton = cancel;
        viewport.Controls.Add(body);
        Controls.Add(viewport);
        void FitBody()
        {
            // Reserve room for the tabs, grid and selected-row preview.
            var rows = body.GetRowHeights();
            if (rows.Length != 6) return;
            var minimum = body.Padding.Vertical + rows.Take(5).Sum() + LogicalToDeviceUnits(244);
            body.Height = Math.Max(viewport.ClientSize.Height, minimum);
        }
        viewport.Resize += (_, _) => FitBody();
        body.Layout += (_, _) => FitBody();
        Shown += (_, _) => FitBody();
        Controls.Add(footer);
        Controls.Add(header);

        BindReport(initialReport);
    }

    public string? SelectedModel => modelSelector.SelectedItem?.ToString();

    public (string TaskTitle, string? ImplementationHint)? RequestedCodePrompt { get; private set; }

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
        var selectedKnowledge = knowledgeRows.Where(r => r.Apply).Select(r => r.Item).ToArray();

        return new ProjectIntelligenceSelection(
            updatedReport,
            selectedMilestones,
            selectedTasks,
            selectedDecisions,
            selectedKnowledge,
            updatePurposeCheck.Checked && !string.IsNullOrWhiteSpace(updatedReport.ProjectPurpose),
            updatePhaseCheck.Checked,
            saveSummaryCheck.Checked);
    }

    private static CheckEdit CreateCleanCheckEdit(string text, Font font, Color foreColor, string accessibleName)
    {
        var p = UiTheme.Current;
        var check = new CheckEdit
        {
            Text = text,
            AccessibleName = accessibleName
        };
        check.LookAndFeel.UseDefaultLookAndFeel = true;
        check.Properties.LookAndFeel.UseDefaultLookAndFeel = true;

        void ApplyTextStyle(AppearanceObject appearance, Color color)
        {
            appearance.ForeColor = color;
            appearance.Font = font;
            appearance.TextOptions.HotkeyPrefix = HKeyPrefix.None;
            appearance.TextOptions.Trimming = Trimming.EllipsisCharacter;
            appearance.Options.UseForeColor = true;
            appearance.Options.UseFont = true;
            appearance.Options.UseTextOptions = true;
        }

        ApplyTextStyle(check.Properties.Appearance, foreColor);
        ApplyTextStyle(check.Properties.AppearanceFocused, foreColor);
        ApplyTextStyle(check.Properties.AppearanceDisabled, p.TextSecondary);
        return check;
    }

    private async Task ReRunAnalysisAsync(bool useAi)
    {
        UseWaitCursor = true;
        analyzeAiButton.Enabled = false;
        deepScanButton.Enabled = false;
        applyButton.Enabled = false;
        aiProgressBar.Visible = true;
        providerBadgeLabel.Text = useAi
            ? $"Running token-budgeted local Ollama analysis ({SelectedModel ?? "auto"}) — this may take 10–30s on CPU..."
            : "Refreshing deterministic Deep Scan (Git + Entities + APIs + Modules + Doc Health)...";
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
        foreach (var row in knowledgeRows)
            row.Apply = selectValue;
        foreach (var grid in activeGrids)
            grid.RefreshDataSource();
    }

    private void BindReport(ProjectIntelligenceReport report)
    {
        currentReport = report;
        var p = UiTheme.Current;

        var budgetPart = report.TokenBudget is { } tb ? $"   ·   {tb.DisplaySummary}" : string.Empty;
        providerBadgeLabel.Text = $"Source: {report.Provider} ({report.Model})   ·   {report.Milestones.Count} milestones   ·   {report.Tasks.Count} tasks   ·   {report.Decisions.Count} decisions   ·   {report.KnowledgeNotes.Count} notes{budgetPart}";
        purposeEditor.Text = report.ProjectPurpose;
        purposeEditor.SelectionStart = 0;
        purposeEditor.SelectionLength = 0;

        summaryEditor.Text = report.ExecutiveSummary;
        summaryEditor.SelectionStart = 0;
        summaryEditor.SelectionLength = 0;

        badgesFlow.Controls.Clear();
        var docHealth = report.DocumentationHealth;
        if (docHealth.Confidence == UnderstandingConfidence.High)
            badgesFlow.Controls.Add(UiTheme.Badge($"Docs: {docHealth.Score}% · High", p.SuccessSoft, p.Success, showDot: true));
        else if (docHealth.Confidence == UnderstandingConfidence.Medium)
            badgesFlow.Controls.Add(UiTheme.Badge($"Docs: {docHealth.Score}% · Incomplete", p.WarningSoft, p.Warning, showDot: true));
        else
            badgesFlow.Controls.Add(UiTheme.Badge($"Docs: {docHealth.Score}% · Low Understanding", p.DangerSoft, p.Danger, showDot: true));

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

        if (docHealth.NeedsAttention && !string.IsNullOrWhiteSpace(docHealth.SummaryWarning))
        {
            docWarningText.Text = docHealth.SummaryWarning;
            docWarningText.ToolTip = docHealth.SummaryWarning;
            docWarningCard.Visible = true;
        }
        else
        {
            docWarningCard.Visible = false;
        }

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
        updatePhaseCheck.ToolTip = report.PhaseReason;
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

        knowledgeRows.Clear();
        foreach (var kn in report.KnowledgeNotes)
            knowledgeRows.Add(new KnowledgeRowModel(kn));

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
            AddKnowledgeTab(subTabs);

            var initialTabIndex = taskRows.Any(t => t.Item.Category == IntelligenceTaskCategory.Next) ? 1 : 0;
            subTabs.InnerTabs.SelectedPageChanged += (_, _) =>
            {
                var idx = subTabs.InnerTabs.SelectedTabPageIndex;
                if (idx >= 0 && idx < activeGrids.Count && activeGrids[idx].MainView is GridView activeView)
                    UpdateDetailPreview(activeView.GetFocusedRow());
                else
                    UpdateDetailPreview(null);
            };
            subTabs.SelectTab(initialTabIndex);
            tabsHost.Controls.Add(subTabs);

            if (initialTabIndex < activeGrids.Count && activeGrids[initialTabIndex].MainView is GridView initialView)
                UpdateDetailPreview(initialView.GetFocusedRow());
            else
                UpdateDetailPreview(null);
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

    private void AddKnowledgeTab(DevExpressSubTabs subTabs)
    {
        var items = new BindingList<KnowledgeRowModel>(knowledgeRows.ToList());
        var grid = CreateSelectableGrid(items);
        activeGrids.Add(grid);
        subTabs.AddTab($"Knowledge ({items.Count})", grid, new Padding(0));
    }

    private GridControl CreateSelectableGrid(object dataSource)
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
        view.OptionsHint.ShowCellHints = true;
        view.RowHeight = 32;

        foreach (DevExpress.XtraGrid.Columns.GridColumn col in view.Columns)
        {
            if (col.FieldName == "Apply")
            {
                col.Caption = "Sync";
                col.OptionsColumn.AllowEdit = true;
                col.OptionsColumn.ReadOnly = false;
                col.OptionsColumn.FixedWidth = true;
                col.MinWidth = 54;
                col.MaxWidth = 60;
                col.Width = 56;
            }
            else if (col.FieldName is "Item" or "Details" or "Description" or "Content")
            {
                col.Visible = false;
            }
            else
            {
                col.OptionsColumn.AllowEdit = false;
                col.OptionsColumn.ReadOnly = true;
                if (col.FieldName is "Priority" or "Status")
                {
                    col.OptionsColumn.FixedWidth = true;
                    col.MinWidth = 82;
                    col.MaxWidth = 96;
                    col.Width = 88;
                }
                else if (col.FieldName == "Tracking")
                {
                    col.OptionsColumn.FixedWidth = true;
                    col.MinWidth = 104;
                    col.MaxWidth = 122;
                    col.Width = 114;
                }
                else if (col.FieldName == "Milestone")
                {
                    col.MinWidth = 120;
                    col.MaxWidth = 190;
                    col.Width = 150;
                }
                else if (col.FieldName == "Source")
                {
                    col.MinWidth = 135;
                    col.MaxWidth = 220;
                    col.Width = 175;
                }
                else if (col.FieldName == "Rationale")
                {
                    col.MinWidth = 220;
                    col.Width = 320;
                }
                else if (col.FieldName == "Title")
                {
                    col.MinWidth = 260;
                    col.Width = 420;
                }
            }
        }

        view.FocusedRowChanged += (_, _) => UpdateDetailPreview(view.GetFocusedRow());
        view.RowClick += (_, _) => UpdateDetailPreview(view.GetFocusedRow());
        return grid;
    }

    private void UpdateDetailPreview(object? row)
    {
        focusedTaskRow = row as TaskRowModel;
        codePromptButton.Visible = focusedTaskRow is not null;

        switch (row)
        {
            case TaskRowModel task:
                detailTitleLabel.Text = task.Title;
                var msPart = string.IsNullOrWhiteSpace(task.Item.MilestoneTitle) ? string.Empty : $"Milestone: {task.Item.MilestoneTitle}   ·   ";
                var hintPart = string.IsNullOrWhiteSpace(task.Item.ImplementationHint) ? task.Details : task.Item.ImplementationHint;
                detailBodyLabel.Text = $"{msPart}Priority: {task.Priority}   ·   Source: {task.Source}   ·   {hintPart}";
                break;
            case MilestoneRowModel ms:
                detailTitleLabel.Text = ms.Title;
                detailBodyLabel.Text = $"Status: {ms.Status}   ·   Source: {ms.Source}   ·   {ms.Description}";
                break;
            case DecisionRowModel dec:
                detailTitleLabel.Text = dec.Title;
                detailBodyLabel.Text = $"Source: {dec.Source}   ·   {dec.Rationale}";
                break;
            case KnowledgeRowModel kn:
                detailTitleLabel.Text = kn.Title;
                detailBodyLabel.Text = $"Source: {kn.Source}   ·   {kn.Content.Replace('\n', ' ').Replace('\r', ' ')}";
                break;
            default:
                detailTitleLabel.Text = "Select any row above to inspect its full title, code hint, and source details.";
                detailBodyLabel.Text = "Checked items will be synced cleanly into your local SQLite workspace without creating duplicates.";
                break;
        }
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

    private sealed class KnowledgeRowModel
    {
        public KnowledgeRowModel(ExtractedKnowledgeItem item)
        {
            Item = item;
            Apply = item.SelectedByDefault;
        }

        public bool Apply { get; set; }
        public string Title => Item.Title;
        public string Source => Item.Source;
        public string Content => Item.Content;
        public ExtractedKnowledgeItem Item { get; }
    }
}
