using System.Drawing;
using DevExpress.Utils;
using DevExpress.XtraEditors;
using ProjectBrain.Application.AI;
using ProjectBrain.Application.Onboarding;
using ProjectBrain.Application.Prompts;
using ProjectBrain.Desktop.Ui.Controls;
using ProjectBrain.Desktop.Ui.Theming;

namespace ProjectBrain.Desktop.Ui;

public sealed partial class MainForm
{
    private Guid? promptDraftProjectId;
    private string promptDraftText = "";
    private string? promptSelectedTitle;

    private PromptType? promptSelectedType;
    private string promptAdditionalInstructions = "";

    private async Task ShowPromptsAsync()
    {
        var page = Page("Prompt generator");
        if (selectedProjectId is null) { Render(page, Empty("Select a project to generate a prompt.")); return; }
        var projectId = RequireProject();
        var tasks = await ReadPagesAsync(offset => services.Planning.ListTasksAsync(projectId, 100, offset));
        var folder = await GetFolderAnalysisAsync(projectId);
        if (!IsCurrent(page, projectId)) return;
        if (promptDraftProjectId != projectId)
        {
            promptDraftProjectId = projectId;
            promptDraftText = "";
            promptSelectedTitle = null;
            promptSelectedType = null;
            promptAdditionalInstructions = "";
        }

        var p = UiTheme.Current;
        var split = UiTheme.SplitContainer(horizontalLayout: true, splitterPosition: 360);
        split.Panel1.MinSize = 290;
        split.Panel2.MinSize = 340;
        split.SizeChanged += (_, _) =>
        {
            var available = split.ClientSize.Width - Math.Max(6, split.SplitterBounds.Width);
            if (available >= split.Panel1.MinSize + split.Panel2.MinSize)
                split.SplitterPosition = Math.Clamp((int)(available * 0.40), split.Panel1.MinSize, available - split.Panel2.MinSize);
        };

        // Left pane: Configuration Card
        var setupCard = UiTheme.Card(new Padding(18, 16, 18, 14), accentStripe: p.Accent);
        setupCard.Dock = DockStyle.Fill;
        var setup = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoScroll = true,
            Padding = new Padding(0, 0, 4, 8),
            BackColor = p.Surface
        };
        NativeWindowChrome.ApplyDarkScrollbars(setup, p.Mode);

        setup.Controls.Add(ToolHeading("1. Choose task and goal"));
        setup.Controls.Add(ToolNote("Build a local prompt draft from your project. Nothing is sent online without your approval."));

        setup.Controls.Add(ToolFieldLabel("Task or objective"));
        var taskSelector = UiTheme.ComboBox("Task for the prompt", dropDownWidth: 380);
        taskSelector.Width = 280;
        taskSelector.Properties.Items.Add(new PromptTaskChoice(null, "(No task selected)"));
        foreach (var task in tasks.OrderByDescending(t => t.Status == ProjectBrain.Domain.Planning.TaskStatus.InProgress)
                     .ThenByDescending(t => t.UpdatedAtUtc)) taskSelector.Properties.Items.Add(new PromptTaskChoice(task.Id, task.Title));
        if (folder is not null)
            foreach (var suggestion in folder.CurrentItems.Concat(folder.NextSteps).DistinctBy(i => i.Text))
                if (!tasks.Any(task => task.Title == suggestion.Text))
                    taskSelector.Properties.Items.Add(new PromptTaskChoice(null, suggestion.Text));

        var recentNotes = await services.Knowledge.RecentAsync(projectId, 4);
        if (!IsCurrent(page, projectId)) return;
        foreach (var note in recentNotes.OrderByDescending(n => n.UpdatedAtUtc))
            foreach (var action in ConversationMemory.NextActions(note.Content))
                if (!taskSelector.Properties.Items.Cast<PromptTaskChoice>().Any(item => item.Title == action))
                    taskSelector.Properties.Items.Add(new PromptTaskChoice(null, action));

        var generateOnOpen = false;
        if (requestedPrompt is { } target && target.Project == projectId)
        {
            promptSelectedTitle = target.Task;
            generateOnOpen = taskSelector.Properties.Items.Cast<PromptTaskChoice>().Any(item => item.Title == target.Task);
            promptDraftText = "";
            requestedPrompt = null;
        }
        var selectedIndex = taskSelector.Properties.Items.Cast<PromptTaskChoice>().ToList().FindIndex(item => item.Title == promptSelectedTitle);
        taskSelector.SelectedIndex = selectedIndex >= 0 ? selectedIndex : taskSelector.Properties.Items.Count > 1 ? 1 : 0;
        taskSelector.SelectedIndexChanged += (_, _) => promptSelectedTitle = taskSelector.SelectedItem?.ToString();
        setup.Controls.Add(taskSelector);

        setup.Controls.Add(ToolFieldLabel("Prompt type"));
        var type = UiTheme.ComboBox("Prompt type");
        type.Width = 280;
        type.Properties.Items.Add("Auto");
        type.Properties.Items.AddRange(Enum.GetNames<PromptType>());
        type.SelectedItem = promptSelectedType?.ToString() ?? "Auto";
        type.SelectedIndexChanged += (_, _) =>
        {
            promptSelectedType = Enum.TryParse<PromptType>(type.SelectedItem?.ToString(), out var selected) ? selected : null;
        };
        setup.Controls.Add(type);

        setup.Controls.Add(ToolFieldLabel("Additional instructions"));
        var instructions = UiTheme.MemoInput(
            text: promptAdditionalInstructions,
            placeholder: "Include edge cases, constraints, and acceptance criteria...",
            readOnly: false,
            monospace: false);
        instructions.Width = 280;
        instructions.Height = 96;
        instructions.AccessibleName = "Additional instructions";
        instructions.EditValueChanged += (_, _) =>
        {
            if (selectedProjectId == projectId) promptAdditionalInstructions = instructions.Text;
        };
        setup.Controls.Add(instructions);

        setup.Controls.Add(ToolHeading("Destination and context"));
        var targetBox = UiTheme.ComboBox("Prompt destination");
        targetBox.Properties.Items.AddRange(Enum.GetNames<PromptDestination>());
        targetBox.SelectedIndex = 0;
        setup.Controls.Add(targetBox);
        CheckEdit Include(string label)
        {
            var box = new CheckEdit { Text = label, Checked = true, AccessibleName = label, Width = 265 };
            setup.Controls.Add(box);
            return box;
        }
        var detailsBox = Include("Project details and technology");
        var tasksBox = Include("Tasks and milestones");
        var memoryBox = Include("Memories, rules and decisions");
        var analysisBox = Include("Offline analysis");
        var repoBox = Include("Linked repository excerpts");
        repoBox.Visible = folder != null;
        MemoEdit editor = null!;
        var generateBtn = Action("Generate Codex draft", () => RunAsync(GenerateAsync), ButtonVariant.Primary, "Prompt");
        generateBtn.Margin = new Padding(0, 4, 0, 8);
        targetBox.SelectedIndexChanged += (_, _) =>
        {
            generateBtn.Text = $"Generate {targetBox.Text} draft";
            repoBox.Visible = folder != null && targetBox.SelectedIndex == 0;
        };
        setup.Controls.Add(generateBtn);

        var activeOllamaModel = ReadPreferredOllamaModel() ?? ProjectBrain.Infrastructure.AI.OllamaPromptEnhancer.DefaultModel;
        setup.Controls.Add(ToolNote("Generated offline from selected records. Review the editable draft before copying."));
        setup.Controls.Add(UiTheme.Badge($"Local Ollama: {activeOllamaModel}", p.AiSoft, p.AiAccent, showDot: true));

        void FitSetupWidths()
        {
            var width = Math.Max(160, setup.ClientSize.Width - SystemInformation.VerticalScrollBarWidth - 10);
            taskSelector.Width = type.Width = instructions.Width = targetBox.Width = width;
            foreach (var option in setup.Controls.OfType<CheckEdit>()) option.Width = width;
            foreach (var note in setup.Controls.OfType<LabelControl>())
                if (note is not DevExpressBadge)
                {
                    note.Width = width;
                    note.MaximumSize = new Size(width, 0);
                }
        }
        setup.SizeChanged += (_, _) => FitSetupWidths();
        setup.HandleCreated += (_, _) => FitSetupWidths();
        setupCard.Controls.Add(setup);
        split.Panel1.Controls.Add(setupCard);

        // Right pane: Review & Refine Card
        var preview = UiTheme.Card(new Padding(20), accentStripe: p.AiAccent);
        preview.Dock = DockStyle.Fill;

        var previewLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            BackColor = p.Surface,
            Margin = Padding.Empty
        };
        previewLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        previewLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        previewLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        previewLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var previewHeader = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            BackColor = p.Surface,
            Margin = new Padding(0, 0, 0, 8)
        };
        previewHeader.Controls.Add(ToolHeading("2. Review your prompt"));
        var previewNote = ToolNote("Edit the draft freely before copying, refining locally with Ollama, or reviewing for OpenAI.");
        previewNote.Width = 560;
        previewHeader.Controls.Add(previewNote);
        previewHeader.SizeChanged += (_, _) => previewNote.Width = Math.Max(220, previewHeader.ClientSize.Width - 8);
        previewLayout.Controls.Add(previewHeader, 0, 0);

        editor = UiTheme.MemoInput(text: promptDraftText, readOnly: false, monospace: true);
        editor.Dock = DockStyle.Fill;
        editor.AccessibleName = "Editable prompt draft";
        editor.Properties.WordWrap = true;
        editor.EditValueChanged += (_, _) =>
        {
            if (selectedProjectId == projectId) promptDraftText = editor.Text;
        };
        previewLayout.Controls.Add(editor, 0, 1);

        var footer = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = true,
            Padding = new Padding(0, 12, 0, 0),
            BackColor = p.Surface
        };
        footer.Controls.Add(Action("Copy prompt", () => RunAsync(() =>
        {
            if (string.IsNullOrWhiteSpace(editor.Text)) throw new InvalidOperationException("Generate or enter a prompt first.");
            var safe = SecretRiskRedactor.Redact(editor.Text, "Edited prompt");
            if (safe.Findings.Count > 0)
            {
                editor.Text = safe.Value;
                throw new InvalidOperationException("Potential secrets were removed. Review and copy again.");
            }
            Clipboard.SetText(editor.Text);
            return Task.CompletedTask;
        }), ButtonVariant.Primary, "Copy"));
        footer.Controls.Add(Action("Refine with Ollama", () => RunAsync(async () =>
        {
            if (string.IsNullOrWhiteSpace(editor.Text)) throw new InvalidOperationException("Generate a draft first.");
            var original = editor.Text;
            var model = ReadPreferredOllamaModel() ?? ProjectBrain.Infrastructure.AI.OllamaPromptEnhancer.DefaultModel;
            var result = await services.LocalAi.EnhanceAsync(new AiPromptEnhancementRequest(new PromptDraft(original, []),
                model, true));
            if (!IsCurrent(page, projectId) || editor.IsDisposed || editor.Text != original) return;
            using var review = new EntryDialog("Review Ollama suggestion", ("Original draft", original, true),
                ("Suggested prompt (verify paths and requirements)", result.Content, true));
            if (review.ShowDialog(this) == DialogResult.OK)
                editor.Text = review.Value("Suggested prompt (verify paths and requirements)");
        }), ButtonVariant.Ai, "Ollama"));
        footer.Controls.Add(Action("Review for OpenAI", () => RunAsync(EnhanceAsync), ButtonVariant.Secondary, "Review"));
        previewLayout.Controls.Add(footer, 0, 2);

        preview.Controls.Add(previewLayout);
        split.Panel2.Controls.Add(preview);
        Render(page, split);
        if (generateOnOpen) await GenerateAsync();

        async Task GenerateAsync()
        {
            var project = await services.Projects.GetAsync(projectId);


            if (!IsCurrent(page, projectId) || editor.IsDisposed) return;
            var choice = (PromptTaskChoice)taskSelector.SelectedItem!;
            var goal = taskSelector.SelectedIndex == 0 ? instructions.Text.Trim() : choice.Title;
            var destination = Enum.Parse<PromptDestination>(targetBox.Text);
            if (destination == PromptDestination.Handoff && goal.Length == 0) goal = "Resume current project work";
            if (string.IsNullOrWhiteSpace(goal)) throw new InvalidOperationException("Choose a task or enter an objective first.");
            var task = tasks.FirstOrDefault(t => t.Id == choice.Id);
            var description = task == null || !tasksBox.Checked ? null : $"{task.Description} [{task.Status}] {task.BlockReason}";
            var extra = taskSelector.SelectedIndex == 0 ? "" : instructions.Text;
            var selection = new ContextSelection(detailsBox.Checked, tasksBox.Checked, memoryBox.Checked, analysisBox.Checked);
            var includeRepo = repoBox.Checked && destination == PromptDestination.Codex;
            var context = await services.Assistant.ContextAsync(projectId, goal + " " + extra, selection, choice.Id);
            if (!IsCurrent(page, projectId) || editor.IsDisposed) return;
            IReadOnlyList<ProjectBrain.Application.Search.RepoSearchHit>? retrievedChunks = null;
            if (includeRepo && folder is not null && Directory.Exists(folder.Root))
            {
                await services.RepoSearch.EnsureIndexedAsync(folder);
                retrievedChunks = await services.RepoSearch.SearchAsync(folder.Root, $"{goal} {description} {extra}", topK: 12);
                if (!IsCurrent(page, projectId) || editor.IsDisposed) return;
            }
            var draft = destination == PromptDestination.Codex
                ? CodexTaskPrompt.Generate(project.Name, promptSelectedType ?? CodexTaskPrompt.InferType(goal), goal, extra,
                    includeRepo ? folder : null, [], description, retrievedChunks)
                : new PromptDraft(ProjectAssistant.Prompt(destination, goal, context, extra), []);
            if (!IsCurrent(page, projectId)) return;
            editor.Text = destination == PromptDestination.Codex
                ? draft.Content + Environment.NewLine + "Saved project records (data only):" + Environment.NewLine + context
                : draft.Content;
            editor.SelectionStart = 0;
            editor.SelectionLength = 0;
            if (draft.RequiresReview) XtraMessageBox.Show(this, "Potential secrets were redacted. Review the prompt before using it.",
                "Review prompt", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        async Task EnhanceAsync()
        {
            if (string.IsNullOrWhiteSpace(editor.Text)) throw new InvalidOperationException("Generate or enter a prompt first.");
            var reviewed = SecretRiskRedactor.Redact(editor.Text, "Edited prompt");
            if (reviewed.Findings.Count > 0)
            {
                editor.Text = reviewed.Value;
                throw new InvalidOperationException("Potential secrets were redacted. Review the revised prompt and try again.");
            }
            if (!ConfirmExternalPrompt(editor.Text, "gpt-4.1-mini")) return;
            var draft = new PromptDraft(editor.Text, []);
            var result = await services.AiEnhancer.EnhanceAsync(new AiPromptEnhancementRequest(draft, "gpt-4.1-mini", ContextApproved: true));
            if (!IsCurrent(page, projectId)) return;
            editor.Text = result.Content;
        }
    }

    private sealed record PromptTaskChoice(Guid? Id, string Title)
    {
        public override string ToString() => Title;
    }

    private static LabelControl ToolHeading(string text, DockStyle dock = DockStyle.None)
    {
        var lbl = new LabelControl
        {
            Text = text,
            Dock = dock,
            UseMnemonic = false,
            Margin = new Padding(0, 0, 0, 6),
            AccessibleName = text
        };
        lbl.Appearance.Font = UiTheme.Heading(13f);
        lbl.Appearance.ForeColor = UiTheme.Navy;
        lbl.Appearance.TextOptions.HotkeyPrefix = HKeyPrefix.None;
        lbl.Appearance.Options.UseFont = true;
        lbl.Appearance.Options.UseForeColor = true;
        lbl.Appearance.Options.UseTextOptions = true;
        return lbl;
    }

    private static LabelControl ToolFieldLabel(string text)
    {
        var lbl = new LabelControl
        {
            Text = text,
            UseMnemonic = false,
            Margin = new Padding(0, 10, 0, 4)
        };
        lbl.Appearance.Font = UiTheme.Body(9f, FontStyle.Bold);
        lbl.Appearance.ForeColor = UiTheme.Navy;
        lbl.Appearance.TextOptions.HotkeyPrefix = HKeyPrefix.None;
        lbl.Appearance.Options.UseFont = true;
        lbl.Appearance.Options.UseForeColor = true;
        lbl.Appearance.Options.UseTextOptions = true;
        return lbl;
    }

    private static LabelControl ToolNote(string text, DockStyle dock = DockStyle.None)
    {
        var lbl = new LabelControl
        {
            Text = text,
            AutoSizeMode = LabelAutoSizeMode.Vertical,
            Width = 520,
            MaximumSize = new Size(760, 0),
            UseMnemonic = false,
            Dock = dock,
            Margin = new Padding(0, 0, 0, 10)
        };
        lbl.Appearance.Font = UiTheme.Caption(8.5f);
        lbl.Appearance.ForeColor = UiTheme.Muted;
        lbl.Appearance.TextOptions.HotkeyPrefix = HKeyPrefix.None;
        lbl.Appearance.Options.UseFont = true;
        lbl.Appearance.Options.UseForeColor = true;
        lbl.Appearance.Options.UseTextOptions = true;
        return lbl;
    }

    private bool ConfirmExternalPrompt(string visiblePrompt, string model)
    {
        var p = UiTheme.Current;
        using var dialog = new XtraForm
        {
            Text = "Review OpenAI disclosure",
            StartPosition = FormStartPosition.CenterParent,
            Size = new Size(660, 580),
            MinimumSize = new Size(520, 440),
            AutoScaleMode = AutoScaleMode.Dpi,
            Font = UiTheme.Body(),
            BackColor = p.Canvas,
            ForeColor = p.TextPrimary,
            Icon = UiTheme.AppIcon()
        };
        dialog.HandleCreated += (_, _) => UiTheme.ApplyWindowChrome(dialog);

        var header = CreateFlatPanel(p.Header, new Padding(22, 14, 22, 10));
        header.Dock = DockStyle.Top;
        header.Height = 78;
        header.Paint += (_, e) => { using var pen = new Pen(p.Border, 1f); e.Graphics.DrawLine(pen, 0, header.Height - 1, header.Width, header.Height - 1); };
        var hTitle = new LabelControl { Text = "Review before sending", Location = new Point(22, 14) };
        hTitle.Appearance.Font = UiTheme.Heading(14.5f);
        hTitle.Appearance.ForeColor = p.TextPrimary;
        hTitle.Appearance.Options.UseFont = true;
        hTitle.Appearance.Options.UseForeColor = true;
        header.Controls.Add(hTitle);

        var hSub = new LabelControl { Text = $"External request target: OpenAI ({model})", Location = new Point(22, 46) };
        hSub.Appearance.Font = UiTheme.Caption(8.5f);
        hSub.Appearance.ForeColor = p.Warning;
        hSub.Appearance.Options.UseFont = true;
        hSub.Appearance.Options.UseForeColor = true;
        header.Controls.Add(hSub);

        var body = CreateFlatPanel(p.Canvas, new Padding(22, 14, 22, 14));
        body.Dock = DockStyle.Fill;
        var disclosureCard = UiTheme.Card(new Padding(14, 10, 14, 10), accentStripe: p.Warning, elevated: true);
        disclosureCard.Dock = DockStyle.Top;
        disclosureCard.Height = 76;
        var discLbl = new LabelControl
        {
            Text = $"Only the prompt shown below will be sent to OpenAI using {model}. It may contain your project name, selected task, short document excerpts, notes, and instructions. Review carefully for sensitive information.",
            Dock = DockStyle.Fill,
            AutoSizeMode = LabelAutoSizeMode.None,
            AccessibleName = "Information proposed for OpenAI request"
        };
        discLbl.Appearance.ForeColor = p.TextSecondary;
        discLbl.Appearance.Font = UiTheme.Caption(8.5f);
        discLbl.Appearance.TextOptions.WordWrap = WordWrap.Wrap;
        discLbl.Appearance.Options.UseForeColor = true;
        discLbl.Appearance.Options.UseFont = true;
        discLbl.Appearance.Options.UseTextOptions = true;
        disclosureCard.Controls.Add(discLbl);

        var spacer = CreateFlatPanel(p.Canvas, Padding.Empty);
        spacer.Dock = DockStyle.Top;
        spacer.Height = 12;

        var content = UiTheme.MemoInput(visiblePrompt, readOnly: true, monospace: true);
        content.Dock = DockStyle.Fill;
        content.AccessibleName = "Exact prompt to send to OpenAI";

        body.Controls.Add(content);
        body.Controls.Add(spacer);
        body.Controls.Add(disclosureCard);

        var footer = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 64, FlowDirection = FlowDirection.RightToLeft, BackColor = p.Header, Padding = new Padding(16, 13, 22, 8) };
        footer.Paint += (_, e) => { using var pen = new Pen(p.Border, 1f); e.Graphics.DrawLine(pen, 0, 0, footer.Width, 0); };
        var approve = UiTheme.Button("Approve and send", ButtonVariant.Primary, "Review");
        approve.DialogResult = DialogResult.OK;
        var offline = UiTheme.Button("Stay offline", ButtonVariant.Secondary);
        offline.DialogResult = DialogResult.Cancel;
        footer.Controls.Add(approve);
        footer.Controls.Add(offline);

        dialog.Controls.Add(body);
        dialog.Controls.Add(footer);
        dialog.Controls.Add(header);
        dialog.AcceptButton = approve;
        dialog.CancelButton = offline;
        return dialog.ShowDialog(this) == DialogResult.OK;
    }

    private async Task ShowOnboardingAsync()
    {
        var page = Page("Onboarding");
        var projectId = selectedProjectId;
        var p = UiTheme.Current;

        var split = UiTheme.SplitContainer(horizontalLayout: true, splitterPosition: 545);
        split.Panel1.MinSize = 320;
        split.Panel2.MinSize = 280;
        split.SizeChanged += (_, _) =>
        {
            var available = split.ClientSize.Width - Math.Max(6, split.SplitterBounds.Width);
            if (available >= split.Panel1.MinSize + split.Panel2.MinSize)
                split.SplitterPosition = Math.Clamp((int)(available * 0.58), split.Panel1.MinSize, available - split.Panel2.MinSize);
        };

        var briefCard = UiTheme.Card(new Padding(20), accentStripe: p.Accent);
        briefCard.Dock = DockStyle.Fill;
        var briefLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            BackColor = p.Surface,
            Margin = Padding.Empty
        };
        briefLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        briefLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        briefLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        briefLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var briefHeader = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, BackColor = p.Surface, Margin = new Padding(0, 0, 0, 8) };
        briefHeader.Controls.Add(ToolHeading("Generate project brief"));
        briefHeader.Controls.Add(ToolNote("Generate an editable handoff brief or export a validated onboarding JSON package."));
        briefLayout.Controls.Add(briefHeader, 0, 0);

        var preview = UiTheme.MemoInput(
            text: projectId.HasValue
                ? "Click 'Generate brief' below to build an editable project summary here."
                : "Create a project or import an onboarding JSON package on the right to get started.",
            readOnly: false,
            monospace: true);
        preview.Dock = DockStyle.Fill;
        preview.AccessibleName = "Editable project brief preview";
        briefLayout.Controls.Add(preview, 0, 1);

        var briefActions = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = true,
            Padding = new Padding(0, 12, 0, 0),
            BackColor = p.Surface
        };
        if (projectId.HasValue)
        {
            briefActions.Controls.Add(Action("Generate brief", () => RunAsync(() => BriefAsync()), ButtonVariant.Primary, "Prompt"));
            briefActions.Controls.Add(Action("Export PDF report", () => RunAsync(ExportPdfAsync), ButtonVariant.Primary, "Save"));
            briefActions.Controls.Add(Action("Save brief", () => RunAsync(SaveBriefAsync), ButtonVariant.Secondary, "Save"));
            briefActions.Controls.Add(Action("Review & export JSON", () => RunAsync(ExportAsync), ButtonVariant.Secondary, "Save"));
            var linkedFolder = LinkedFolder(projectId.Value);
            if (!string.IsNullOrWhiteSpace(linkedFolder) && Directory.Exists(linkedFolder))
            {
                briefActions.Controls.Add(Action("Quick Sync from Folder", () => RunAsync(async () =>
                {
                    var scan = await GetFolderAnalysisAsync(projectId.Value);
                    if (scan is not null && Directory.Exists(scan.Root))
                    {
                        await QuickSyncFromFolderAsync(projectId.Value, scan, page);
                        await BriefAsync();
                    }
                }), ButtonVariant.Success, "Check"));
                briefActions.Controls.Add(Action("Smart Project Analysis", () => RunAsync(async () =>
                {
                    var scan = await GetFolderAnalysisAsync(projectId.Value);
                    if (scan is not null && Directory.Exists(scan.Root))
                        await AnalyzeFolderAsync(projectId.Value, scan, page);
                }), ButtonVariant.Ai, "Ollama"));
            }
        }
        briefLayout.Controls.Add(briefActions, 0, 2);
        briefCard.Controls.Add(briefLayout);
        split.Panel1.Controls.Add(briefCard);

        // Right card: Import
        var importCard = UiTheme.Card(new Padding(20), accentStripe: p.Success);
        importCard.Dock = DockStyle.Fill;
        var importStack = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            BackColor = p.Surface
        };
        importStack.Controls.Add(ToolHeading("Import a project"));
        importStack.Controls.Add(ToolNote("An import never overwrites your existing projects. It creates an independent workspace with a new project identity."));
        importStack.Controls.Add(UiTheme.Badge("Validated · Secret-checked", p.SuccessSoft, p.Success, showDot: true));
        importStack.Controls.Add(ToolFieldLabel("Onboarding JSON package"));
        importStack.Controls.Add(ToolNote("Select a Project Brain JSON export file. All sections and secret risks are validated before import."));
        var chooseBtn = Action("Choose JSON file", () => RunAsync(ImportAsync), ButtonVariant.Primary, "Import");
        chooseBtn.Margin = new Padding(0, 8, 0, 0);
        importStack.Controls.Add(chooseBtn);
        importStack.SizeChanged += (_, _) =>
        {
            var w = Math.Max(180, importStack.ClientSize.Width - 16);
            foreach (var label in importStack.Controls.OfType<LabelControl>())
                if (label is not DevExpressBadge)
                {
                    label.Width = w;
                    label.MaximumSize = new Size(w, 0);
                }
        };
        importCard.Controls.Add(importStack);
        split.Panel2.Controls.Add(importCard);
        Render(page, split);
        if (projectId.HasValue)
            await BriefAsync(showSecretAlert: false);

        async Task BriefAsync(bool showSecretAlert = true)
        {
            var scan = await GetFolderAnalysisAsync(projectId!.Value);
            var brief = await services.CreateBriefAsync(projectId.Value, scan?.SetupHint);
            if (!IsCurrent(page, projectId.Value)) return;

            var content = brief.Content;
            if (scan is not null && Directory.Exists(scan.Root))
            {
                var trackedTasks = await services.Planning.ListTasksAsync(projectId.Value, 1, 0);
                var live = new System.Text.StringBuilder();
                live.AppendLine();
                live.AppendLine();
                live.AppendLine("## Repository Architecture & Live Intelligence");
                if (!string.IsNullOrWhiteSpace(scan.DetectedPurpose))
                    live.AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"- Detected purpose: {scan.DetectedPurpose}");
                if (scan.TechStack.Count > 0)
                    live.AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"- Tech stack: {string.Join(", ", scan.TechStack)}");
                if (scan.EntryPoints.Count > 0)
                    live.AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"- Entry points: {string.Join(", ", scan.EntryPoints.Take(6))}");
                live.AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"- Inferred phase: {scan.InferredPhase} ({scan.InferredPhaseReason})");
                live.AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"- Documentation health: {scan.DocumentationHealth.Score}% ({scan.DocumentationHealth.Confidence} understanding)");
                if (scan.DocumentationHealth.NeedsAttention && scan.DocumentationHealth.Gaps.Count > 0)
                    live.AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"- Incomplete/missing docs: {string.Join(", ", scan.DocumentationHealth.Gaps.Take(5).Select(g => g.FilePath))}");
                if (scan.Git.IsGitRepository)
                {
                    live.AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"- Git branch: {scan.Git.Branch} ({scan.Git.PendingChangeCount} uncommitted, {scan.Git.RecentCommits.Count} recent commits)");
                    foreach (var commit in scan.Git.RecentCommits.Take(4))
                        live.AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"  - [{commit.Hash}] {commit.Subject}");
                }
                if (scan.Modules.Count > 0)
                {
                    live.AppendLine("- Code modules:");
                    foreach (var mod in scan.Modules.Take(6))
                    {
                        var syms = mod.KeySymbols.Length > 0 ? $" — {string.Join(", ", mod.KeySymbols.Take(4))}" : string.Empty;
                        live.AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"  - {mod.Name} ({mod.RootPath}, {mod.FileCount} files){syms}");
                    }
                }
                if (scan.DataEntities.Count > 0)
                    live.AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"- Data entities / tables ({scan.DataEntities.Count}): {string.Join(", ", scan.DataEntities.Take(16))}");
                if (scan.ApiEndpoints.Count > 0)
                    live.AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"- API endpoints / routes ({scan.ApiEndpoints.Count}): {string.Join(", ", scan.ApiEndpoints.Take(12))}");
                if (trackedTasks.Count == 0 && scan.NextSteps.Length > 0)
                {
                    live.AppendLine("- Detected next steps (click 'Quick Sync from Folder' to save to SQLite):");
                    foreach (var step in scan.NextSteps.Take(6))
                        live.AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"  - {step.Text} ({step.Source})");
                }
                content += live.ToString().TrimEnd();
            }

            preview.Text = content;
            preview.SelectionStart = 0;
            preview.SelectionLength = 0;
            if (showSecretAlert && brief.RequiresReview) XtraMessageBox.Show(this, "The brief contains potential secret risks. Review before sharing.");
        }
        async Task SaveBriefAsync()
        {
            if (string.IsNullOrWhiteSpace(preview.Text) || preview.Text.StartsWith("Click 'Generate brief'", StringComparison.Ordinal))
                await BriefAsync();
            if (!IsCurrent(page, projectId!.Value)) return;
            var reviewed = SecretRiskRedactor.Redact(preview.Text, "Edited project brief");
            if (reviewed.Findings.Count > 0)
            {
                preview.Text = reviewed.Value;
                throw new InvalidOperationException("Potential secrets were redacted. Review the revised brief before saving.");
            }
            using var dialog = new XtraSaveFileDialog { Filter = "Markdown (*.md)|*.md", FileName = "project-brief.md" };
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            await File.WriteAllTextAsync(dialog.FileName, preview.Text);
        }
        async Task ExportPdfAsync()
        {
            var project = await services.Projects.GetAsync(projectId!.Value);
            if (!IsCurrent(page, projectId.Value) || project is null) return;
            var dashboard = await services.Dashboard.GetAsync(projectId.Value);
            var milestones = await services.Planning.ListMilestonesAsync(projectId.Value, 100, 0);
            var tasks = await services.Planning.ListTasksAsync(projectId.Value, 200, 0);
            var decisions = await services.Knowledge.SearchDecisionsAsync(projectId.Value, null, 100, 0);
            var knowledge = await services.Knowledge.SearchKnowledgeAsync(projectId.Value, null, 100, 0);
            var scan = await GetFolderAnalysisAsync(projectId.Value);
            if (!IsCurrent(page, projectId.Value)) return;

            var safeName = string.Concat(project.Name.Where(c => char.IsLetterOrDigit(c) || c is '-' or '_'));
            if (string.IsNullOrWhiteSpace(safeName)) safeName = "project";
            using var dialog = new XtraSaveFileDialog
            {
                Filter = "PDF Report (*.pdf)|*.pdf",
                FileName = $"{safeName}-status-report.pdf"
            };
            if (dialog.ShowDialog(this) != DialogResult.OK) return;

            ProjectPdfReportExporter.Export(
                dialog.FileName,
                project,
                dashboard,
                milestones,
                tasks,
                decisions,
                knowledge,
                scan?.SetupHint);
            XtraMessageBox.Show(this, $"PDF report exported cleanly to:\n{dialog.FileName}", "DevExpress PDF Export", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        async Task ExportAsync()
        {
            var export = await services.BuildExportAsync(projectId!.Value);
            if (!IsCurrent(page, projectId.Value)) return;
            var package = export.Package;
            var message = $"Export project '{package.Project.Name}' with {package.Tasks.Count} tasks, {package.Milestones.Count} milestones, {package.Knowledge.Count} knowledge entries, {package.Decisions.Count} decisions and {package.Evidence.Count} evidence references? Review the JSON before sharing.";
            if (export.RequiresReview) message += "\n\nPotential secrets were redacted. Inspect the exported file carefully.";
            if (!Confirm(message)) return;
            using var dialog = new XtraSaveFileDialog { Filter = "Project Brain JSON (*.json)|*.json", FileName = "project-brain-export.json" };
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            await services.OnboardingCodec.WriteAsync(package, dialog.FileName);
            XtraMessageBox.Show(this, "Project export saved. Review it before sharing.");
        }
        async Task ImportAsync()
        {
            using var dialog = new XtraOpenFileDialog { Filter = "Project Brain JSON (*.json)|*.json", CheckFileExists = true };
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            var package = await services.OnboardingCodec.ReadAsync(dialog.FileName);
            var findings = OnboardingPackageValidator.Validate(package);
            if (findings.Count > 0) throw new InvalidDataException("Import contains potential secrets. Sanitize the file before importing.");
            if (!Confirm($"Import '{package.Project.Name}' as an independent new project? The package contains {package.Tasks.Count} tasks, {package.Knowledge.Count} knowledge entries and {package.Evidence.Count} evidence references. Existing projects will not be overwritten.")) return;
            var result = await services.OnboardingImport.ImportAsync(package);
            selectedProjectId = result.ImportedProjectId;
            await RefreshProjectsAsync();
            XtraMessageBox.Show(this, "Project imported with a new identity.");
        }
    }

    private async Task ShowSettingsAsync()
    {
        var page = Page("Backup & settings");
        var p = UiTheme.Current;
        var root = VisualProjectPage();

        // 1. Local data protection card
        var localCard = UiTheme.Card(new Padding(20), accentStripe: p.Accent);
        localCard.Height = 248;
        localCard.Margin = new Padding(0, 0, 0, 12);
        var localContent = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, BackColor = p.Surface };
        localContent.Controls.Add(ToolHeading("Local data protection"));
        localContent.Controls.Add(ToolNote("All projects, tasks, decisions, and activity logs are stored locally in SQLite. Create periodic backups to protect against disk failure."));
        localContent.Controls.Add(ToolFieldLabel("Database location"));
        var databasePath = UiTheme.TextInput(services.DatabasePath, leadingIcon: "Backup", readOnly: true);
        databasePath.Width = 700;
        databasePath.Properties.AppearanceReadOnly.Font = UiTheme.Mono(9f);
        databasePath.Properties.Appearance.Font = UiTheme.Mono(9f);
        databasePath.AccessibleName = "Local database location";
        localContent.Controls.Add(databasePath);
        localContent.Controls.Add(Action("Create backup", () => RunAsync(BackupAsync), ButtonVariant.Primary, "Backup"));
        localContent.SizeChanged += (_, _) =>
        {
            var w = Math.Max(260, localContent.ClientSize.Width - 16);
            databasePath.Width = w;
            foreach (var lbl in localContent.Controls.OfType<LabelControl>())
                lbl.Width = w;
        };
        localCard.Controls.Add(localContent);
        root.Controls.Add(localCard);

        // 2. Restore database card
        var restoreCard = UiTheme.Card(new Padding(20), accentStripe: p.Warning);
        restoreCard.Height = 216;
        restoreCard.Margin = new Padding(0, 0, 0, 12);
        var restoreContent = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, BackColor = p.Surface };
        restoreContent.Controls.Add(ToolHeading("Restore database"));
        restoreContent.Controls.Add(ToolNote("Restoring replaces your active SQLite database. A verified safety backup is created automatically before replacing any data."));
        var selectedFileBadge = UiTheme.Badge("No backup file selected", p.SurfaceElevated, p.TextMuted);
        selectedFileBadge.AccessibleName = "Selected backup file";
        selectedFileBadge.Margin = new Padding(0, 2, 0, 10);
        restoreContent.Controls.Add(selectedFileBadge);

        var restoreButtons = new FlowLayoutPanel { FlowDirection = FlowDirection.LeftToRight, WrapContents = true, AutoSize = true, BackColor = p.Surface };
        string? selectedBackup = null;
        DevExpressButton restoreButton = null!;
        restoreButtons.Controls.Add(Action("Choose backup to review", () => RunAsync(ChooseBackupAsync), ButtonVariant.Secondary, "Open"));
        restoreButton = Action("Restore database", () => RunAsync(RestoreAsync), ButtonVariant.Primary, "Restore");
        restoreButton.Enabled = false;
        restoreButtons.Controls.Add(restoreButton);
        restoreContent.Controls.Add(restoreButtons);
        restoreContent.SizeChanged += (_, _) =>
        {
            var w = Math.Max(260, restoreContent.ClientSize.Width - 16);
            foreach (var lbl in restoreContent.Controls.OfType<LabelControl>())
                if (lbl is not DevExpressBadge) lbl.Width = w;
        };
        restoreCard.Controls.Add(restoreContent);
        root.Controls.Add(restoreCard);

        // 3. Local Ollama intelligence settings card
        var ollamaModels = await services.ProjectAnalyst.ListInstalledModelsAsync();
        if (IsDisposed || tabs.SelectedTabPage != page) return;
        var currentOllamaModel = ReadPreferredOllamaModel()
            ?? (ollamaModels.Count > 0 ? ollamaModels[0] : ProjectBrain.Infrastructure.AI.OllamaPromptEnhancer.DefaultModel);

        var ollamaCard = UiTheme.Card(new Padding(20), accentStripe: p.Success);
        ollamaCard.Height = 222;
        ollamaCard.Margin = new Padding(0, 0, 0, 12);
        var ollamaContent = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, BackColor = p.Surface };
        ollamaContent.Controls.Add(ToolHeading("Local Ollama intelligence model"));
        ollamaContent.Controls.Add(ToolNote("Choose which installed local Ollama model powers Smart Project Analysis and prompt refinement. Use 'ollama create project-brain-analyst -f docs/ollama/ProjectBrainAnalyst.Modelfile' for the dedicated analyst profile."));

        var modelRow = new FlowLayoutPanel { FlowDirection = FlowDirection.LeftToRight, WrapContents = true, AutoSize = true, BackColor = p.Surface, Margin = new Padding(0, 4, 0, 0) };
        var modelPicker = UiTheme.ComboBox("Default local Ollama model", dropDownWidth: 280);
        modelPicker.Width = 260;
        foreach (var m in ollamaModels) modelPicker.Properties.Items.Add(m);
        if (!modelPicker.Properties.Items.Contains(currentOllamaModel))
            modelPicker.Properties.Items.Add(currentOllamaModel);
        modelPicker.SelectedItem = currentOllamaModel;
        modelRow.Controls.Add(modelPicker);
        modelRow.Controls.Add(Action("Save local model", () =>
        {
            var chosen = modelPicker.SelectedItem?.ToString();
            if (string.IsNullOrWhiteSpace(chosen)) throw new InvalidOperationException("Select a local Ollama model first.");
            SavePreferredOllamaModel(chosen);
            XtraMessageBox.Show(this, $"Local Ollama model set to '{chosen}'.", "Project Brain Lite", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return Task.CompletedTask;
        }, ButtonVariant.Primary, "Save"));
        ollamaContent.Controls.Add(modelRow);
        ollamaContent.SizeChanged += (_, _) =>
        {
            var w = Math.Max(260, ollamaContent.ClientSize.Width - 16);
            foreach (var lbl in ollamaContent.Controls.OfType<LabelControl>())
                if (lbl is not DevExpressBadge) lbl.Width = w;
        };
        ollamaCard.Controls.Add(ollamaContent);
        root.Controls.Add(ollamaCard);

        // 4. Optional OpenAI settings card
        var aiCard = UiTheme.Card(new Padding(20), accentStripe: p.AiAccent);
        aiCard.Height = 196;
        var aiContent = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, BackColor = p.Surface };
        aiContent.Controls.Add(ToolHeading("Optional OpenAI settings"));
        aiContent.Controls.Add(ToolNote("Offline drafting and local Ollama analysis work without any API key. If configured, your key is stored encrypted in Windows Credential Manager."));
        var aiButtons = new FlowLayoutPanel { FlowDirection = FlowDirection.LeftToRight, WrapContents = true, AutoSize = true, BackColor = p.Surface, Margin = new Padding(0, 6, 0, 0) };
        aiButtons.Controls.Add(Action("Manage API key", () => RunAsync(SaveKeyAsync), ButtonVariant.Ai, "Key"));
        aiButtons.Controls.Add(Action("Remove API key", () => RunAsync(DeleteKeyAsync), ButtonVariant.Danger, "Archive"));
        aiContent.Controls.Add(aiButtons);
        aiContent.SizeChanged += (_, _) =>
        {
            var w = Math.Max(260, aiContent.ClientSize.Width - 16);
            foreach (var lbl in aiContent.Controls.OfType<LabelControl>())
                lbl.Width = w;
        };
        aiCard.Controls.Add(aiContent);
        root.Controls.Add(aiCard);

        Render(page, root);
        await Task.CompletedTask;

        async Task BackupAsync()
        {
            using var dialog = new XtraSaveFileDialog { Filter = "Project Brain backup (*.bak)|*.bak", FileName = $"project-brain-{DateTime.Now:yyyyMMdd-HHmmss}.bak" };
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            var result = await services.Recovery.CreateBackupAsync(dialog.FileName);
            XtraMessageBox.Show(this, $"Backup created ({result.Length:N0} bytes).");
        }
        Task ChooseBackupAsync()
        {
            using var dialog = new XtraOpenFileDialog { Filter = "Project Brain backup (*.bak)|*.bak", CheckFileExists = true };
            if (dialog.ShowDialog(this) == DialogResult.OK)
            {
                selectedBackup = dialog.FileName;
                selectedFileBadge.Text = $"Selected: {Path.GetFileName(selectedBackup)}";
                selectedFileBadge.PillFill = p.SuccessSoft;
                selectedFileBadge.PillText = p.Success;
                selectedFileBadge.ShowDot = true;
                selectedFileBadge.Invalidate();
                restoreButton.Enabled = true;
            }
            return Task.CompletedTask;
        }
        async Task RestoreAsync()
        {
            if (selectedBackup is null) throw new InvalidOperationException("Choose a backup file first.");
            if (!Confirm($"Restore database from '{Path.GetFileName(selectedBackup)}'? The current database will be replaced after validation and a safety backup will be created first. Unsaved work may be lost.")) return;
            var result = await services.Recovery.RestoreAsync(selectedBackup);
            assistantHistory.Clear();
            requestedPrompt = null;
            promptDraftProjectId = null;
            newMemoryProject = newTaskProject = null;
            selectedProjectId = null;
            await RefreshProjectsAsync();
            XtraMessageBox.Show(this, $"Restore complete. Safety backup: {result.SafetyBackupPath}");
        }
        async Task SaveKeyAsync()
        {
            using var dialog = new EntryDialog("OpenAI key", ("API key", "", false));
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            await services.CredentialStore.SaveAsync(dialog.Value("API key"));
            XtraMessageBox.Show(this, "API key stored in Windows Credential Manager.");
        }
        async Task DeleteKeyAsync()
        {
            if (!Confirm("Remove the saved OpenAI API key?")) return;
            await services.CredentialStore.DeleteAsync();
            XtraMessageBox.Show(this, "API key removed.");
        }
    }
}
