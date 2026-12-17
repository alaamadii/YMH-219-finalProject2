using System.Drawing;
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

    private PromptType promptSelectedType = PromptType.Feature;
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
            promptSelectedType = PromptType.Feature;
            promptAdditionalInstructions = "";
        }

        var p = UiTheme.Current;
        var split = new SplitContainer
        {
            Dock = DockStyle.Fill,
            Size = new Size(960, 620),
            SplitterDistance = 360,
            SplitterWidth = 10,
            Panel1MinSize = 290,
            Panel2MinSize = 340,
            BackColor = p.Canvas
        };
        split.Panel1.BackColor = p.Canvas;
        split.Panel2.BackColor = p.Canvas;
        split.SizeChanged += (_, _) =>
        {
            var available = split.ClientSize.Width - split.SplitterWidth;
            if (available >= split.Panel1MinSize + split.Panel2MinSize)
                split.SplitterDistance = Math.Clamp((int)(available * 0.40), split.Panel1MinSize, available - split.Panel2MinSize);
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
        var taskSelector = new ModernComboBox
        {
            AccessibleName = "Task for the prompt",
            DropDownWidth = 380
        };
        taskSelector.Items.Add(new PromptTaskChoice(null, "(No task selected)"));
        foreach (var task in tasks) taskSelector.Items.Add(new PromptTaskChoice(task.Id, task.Title));
        if (folder is not null)
            foreach (var suggestion in folder.NextSteps)
                if (!tasks.Any(task => task.Title == suggestion.Text))
                    taskSelector.Items.Add(new PromptTaskChoice(null, suggestion.Text));

        var generateOnOpen = false;
        if (requestedPrompt is { } target && target.Project == projectId)
        {
            promptSelectedTitle = target.Task;
            generateOnOpen = taskSelector.Items.Cast<PromptTaskChoice>().Any(item => item.Title == target.Task);
            promptDraftText = "";
            requestedPrompt = null;
        }
        var selectedIndex = taskSelector.Items.Cast<PromptTaskChoice>().ToList().FindIndex(item => item.Title == promptSelectedTitle);
        taskSelector.SelectedIndex = selectedIndex >= 0 ? selectedIndex : taskSelector.Items.Count > 1 ? 1 : 0;
        taskSelector.SelectedIndexChanged += (_, _) => promptSelectedTitle = taskSelector.SelectedItem?.ToString();
        var taskFrame = UiTheme.ComboFrame(taskSelector);
        taskFrame.Width = 280;
        setup.Controls.Add(taskFrame);

        setup.Controls.Add(ToolFieldLabel("Prompt type"));
        var type = new ModernComboBox { AccessibleName = "Prompt type" };
        type.Items.AddRange(Enum.GetNames<PromptType>());
        type.SelectedItem = promptSelectedType.ToString();
        type.SelectedIndexChanged += (_, _) =>
        {
            if (Enum.TryParse<PromptType>(type.SelectedItem?.ToString(), out var selected)) promptSelectedType = selected;
        };
        var typeFrame = UiTheme.ComboFrame(type);
        typeFrame.Width = 280;
        setup.Controls.Add(typeFrame);

        setup.Controls.Add(ToolFieldLabel("Additional instructions"));
        var instructions = new TextBox
        {
            Width = 280,
            Height = 100,
            Multiline = true,
            ScrollBars = ScrollBars.Vertical,
            PlaceholderText = "Include edge cases, constraints, and acceptance criteria...",
            AccessibleName = "Additional instructions",
            Text = promptAdditionalInstructions
        };
        instructions.TextChanged += (_, _) =>
        {
            if (selectedProjectId == projectId) promptAdditionalInstructions = instructions.Text;
        };
        var instructionsFrame = UiTheme.InputFrame(instructions);
        instructionsFrame.Width = 260;
        instructionsFrame.Height = 86;
        setup.Controls.Add(instructionsFrame);

        RichTextBox editor = null!;
        var generateBtn = Action("Generate Codex draft", () => RunAsync(GenerateAsync), ButtonVariant.Primary, "Prompt");
        generateBtn.Margin = new Padding(0, 4, 0, 8);
        setup.Controls.Add(generateBtn);

        setup.Controls.Add(ToolNote("Uses short document excerpts and session notes. Review the editable draft before copying."));
        setup.Controls.Add(UiTheme.Badge("Local Ollama: Qwen2.5-Coder 1.5B", p.AiSoft, p.AiAccent, showDot: true));

        void FitSetupWidths()
        {
            var width = Math.Max(160, setup.ClientSize.Width - SystemInformation.VerticalScrollBarWidth - 10);
            taskFrame.Width = typeFrame.Width = instructionsFrame.Width = width;
            foreach (var note in setup.Controls.OfType<Label>())
                if (note is not ModernBadge) note.MaximumSize = new Size(width, 0);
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
        previewHeader.Controls.Add(ToolNote("Edit the draft freely before copying, refining locally with Ollama, or reviewing for OpenAI."));
        previewLayout.Controls.Add(previewHeader, 0, 0);

        editor = new RichTextBox
        {
            Font = UiTheme.Mono(9.5f),
            Text = promptDraftText,
            AccessibleName = "Editable prompt draft"
        };
        editor.TextChanged += (_, _) =>
        {
            if (selectedProjectId == projectId) promptDraftText = editor.Text;
        };
        var editorFrame = UiTheme.RichTextFrame(editor);
        editorFrame.Dock = DockStyle.Fill;
        previewLayout.Controls.Add(editorFrame, 0, 1);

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
            Clipboard.SetText(editor.Text);
            return Task.CompletedTask;
        }), ButtonVariant.Primary, "Copy"));
        footer.Controls.Add(Action("Refine with Ollama", () => RunAsync(async () =>
        {
            if (string.IsNullOrWhiteSpace(editor.Text)) throw new InvalidOperationException("Generate a draft first.");
            var original = editor.Text;
            var result = await services.LocalAi.EnhanceAsync(new AiPromptEnhancementRequest(new PromptDraft(original, []),
                ProjectBrain.Infrastructure.AI.OllamaPromptEnhancer.DefaultModel, true));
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
            var knowledge = await services.Knowledge.RecentAsync(projectId, 24);
            if (!IsCurrent(page, projectId) || editor.IsDisposed) return;
            var choice = (PromptTaskChoice)taskSelector.SelectedItem!;
            var goal = taskSelector.SelectedIndex == 0 ? instructions.Text.Trim() : choice.Title;
            if (string.IsNullOrWhiteSpace(goal)) throw new InvalidOperationException("Choose a task or enter an objective first.");
            var memory = knowledge.OrderByDescending(k => k.UpdatedAtUtc).Select(k => new PromptContextItem("Memory", k.Title, k.Content));
            var draft = CodexTaskPrompt.Generate(project.Name, promptSelectedType, goal, taskSelector.SelectedIndex == 0 ? "" : instructions.Text,
                folder, memory, tasks.FirstOrDefault(t => t.Id == choice.Id)?.Description);
            if (!IsCurrent(page, projectId)) return;
            editor.Text = draft.Content;
            if (draft.RequiresReview) MessageBox.Show(this, "Potential secrets were redacted. Review the prompt before using it.",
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

    private static Label ToolHeading(string text, DockStyle dock = DockStyle.None) => new()
    {
        Text = text,
        Font = UiTheme.Heading(13f),
        ForeColor = UiTheme.Navy,
        BackColor = Color.Transparent,
        AutoSize = true,
        Dock = dock,
        Margin = new Padding(0, 0, 0, 6),
        AccessibleName = text
    };

    private static Label ToolFieldLabel(string text) => new()
    {
        Text = text,
        Font = UiTheme.Body(9f, FontStyle.Bold),
        ForeColor = UiTheme.Navy,
        BackColor = Color.Transparent,
        AutoSize = true,
        Margin = new Padding(0, 10, 0, 4)
    };

    private static Label ToolNote(string text, DockStyle dock = DockStyle.None) => new()
    {
        Text = text,
        Font = UiTheme.Caption(8.5f),
        ForeColor = UiTheme.Muted,
        BackColor = Color.Transparent,
        AutoSize = true,
        MaximumSize = new Size(460, 0),
        Dock = dock,
        Margin = new Padding(0, 0, 0, 10)
    };

    private bool ConfirmExternalPrompt(string visiblePrompt, string model)
    {
        var p = UiTheme.Current;
        using var dialog = new Form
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

        var header = new Panel { Dock = DockStyle.Top, Height = 78, BackColor = p.Header, Padding = new Padding(22, 14, 22, 10) };
        header.Paint += (_, e) => { using var pen = new Pen(p.Border, 1f); e.Graphics.DrawLine(pen, 0, header.Height - 1, header.Width, header.Height - 1); };
        header.Controls.Add(new Label { Text = "Review before sending", Location = new Point(22, 14), AutoSize = true, Font = UiTheme.Heading(14.5f), ForeColor = p.TextPrimary, BackColor = p.Header });
        header.Controls.Add(new Label { Text = $"External request target: OpenAI ({model})", Location = new Point(22, 46), AutoSize = true, Font = UiTheme.Caption(8.5f), ForeColor = p.Warning, BackColor = p.Header });

        var body = new Panel { Dock = DockStyle.Fill, Padding = new Padding(22, 14, 22, 14), BackColor = p.Canvas };
        var disclosureCard = UiTheme.Card(new Padding(14, 10, 14, 10), accentStripe: p.Warning, elevated: true);
        disclosureCard.Dock = DockStyle.Top;
        disclosureCard.Height = 76;
        disclosureCard.Controls.Add(new Label
        {
            Text = $"Only the prompt shown below will be sent to OpenAI using {model}. It may contain your project name, selected task, short document excerpts, notes, and instructions. Review carefully for sensitive information.",
            Dock = DockStyle.Fill,
            ForeColor = p.TextSecondary,
            BackColor = p.SurfaceElevated,
            Font = UiTheme.Caption(8.5f),
            AccessibleName = "Information proposed for OpenAI request"
        });

        var spacer = new Panel { Dock = DockStyle.Top, Height = 12, BackColor = p.Canvas };
        var content = new RichTextBox
        {
            Text = visiblePrompt,
            ReadOnly = true,
            Font = UiTheme.Mono(9.5f),
            AccessibleName = "Exact prompt to send to OpenAI"
        };
        var contentFrame = UiTheme.RichTextFrame(content);
        contentFrame.Dock = DockStyle.Fill;

        body.Controls.Add(contentFrame);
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

        var split = new SplitContainer
        {
            Dock = DockStyle.Fill,
            Size = new Size(960, 620),
            SplitterDistance = 545,
            SplitterWidth = 10,
            Panel1MinSize = 320,
            Panel2MinSize = 280,
            BackColor = p.Canvas
        };
        split.Panel1.BackColor = p.Canvas;
        split.Panel2.BackColor = p.Canvas;
        split.SizeChanged += (_, _) =>
        {
            var available = split.ClientSize.Width - split.SplitterWidth;
            if (available >= split.Panel1MinSize + split.Panel2MinSize)
                split.SplitterDistance = Math.Clamp((int)(available * 0.58), split.Panel1MinSize, available - split.Panel2MinSize);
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

        var preview = new RichTextBox
        {
            ReadOnly = false,
            Font = UiTheme.Mono(9.5f),
            AccessibleName = "Editable project brief preview",
            Text = projectId.HasValue
                ? "Click 'Generate brief' below to build an editable project summary here."
                : "Create a project or import an onboarding JSON package on the right to get started."
        };
        var previewFrame = UiTheme.RichTextFrame(preview);
        previewFrame.Dock = DockStyle.Fill;
        briefLayout.Controls.Add(previewFrame, 0, 1);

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
            briefActions.Controls.Add(Action("Generate brief", () => RunAsync(BriefAsync), ButtonVariant.Primary, "Prompt"));
            briefActions.Controls.Add(Action("Save brief", () => RunAsync(SaveBriefAsync), ButtonVariant.Secondary, "Save"));
            briefActions.Controls.Add(Action("Review & export JSON", () => RunAsync(ExportAsync), ButtonVariant.Secondary, "Save"));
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
            foreach (var label in importStack.Controls.OfType<Label>())
                if (label is not ModernBadge) label.MaximumSize = new Size(w, 0);
        };
        importCard.Controls.Add(importStack);
        split.Panel2.Controls.Add(importCard);
        Render(page, split);
        await Task.CompletedTask;

        async Task BriefAsync()
        {
            var brief = await services.CreateBriefAsync(projectId!.Value);
            if (!IsCurrent(page, projectId.Value)) return;
            preview.Text = brief.Content;
            if (brief.RequiresReview) MessageBox.Show(this, "The brief contains potential secret risks. Review before sharing.");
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
            using var dialog = new SaveFileDialog { Filter = "Markdown (*.md)|*.md", FileName = "project-brief.md" };
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            await File.WriteAllTextAsync(dialog.FileName, preview.Text);
        }
        async Task ExportAsync()
        {
            var export = await services.BuildExportAsync(projectId!.Value);
            if (!IsCurrent(page, projectId.Value)) return;
            var package = export.Package;
            var message = $"Export project '{package.Project.Name}' with {package.Tasks.Count} tasks, {package.Milestones.Count} milestones, {package.Knowledge.Count} knowledge entries, {package.Decisions.Count} decisions and {package.Evidence.Count} evidence references? Review the JSON before sharing.";
            if (export.RequiresReview) message += "\n\nPotential secrets were redacted. Inspect the exported file carefully.";
            if (!Confirm(message)) return;
            using var dialog = new SaveFileDialog { Filter = "Project Brain JSON (*.json)|*.json", FileName = "project-brain-export.json" };
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            await services.OnboardingCodec.WriteAsync(package, dialog.FileName);
            MessageBox.Show(this, "Project export saved. Review it before sharing.");
        }
        async Task ImportAsync()
        {
            using var dialog = new OpenFileDialog { Filter = "Project Brain JSON (*.json)|*.json", CheckFileExists = true };
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            var package = await services.OnboardingCodec.ReadAsync(dialog.FileName);
            var findings = OnboardingPackageValidator.Validate(package);
            if (findings.Count > 0) throw new InvalidDataException("Import contains potential secrets. Sanitize the file before importing.");
            if (!Confirm($"Import '{package.Project.Name}' as an independent new project? The package contains {package.Tasks.Count} tasks, {package.Knowledge.Count} knowledge entries and {package.Evidence.Count} evidence references. Existing projects will not be overwritten.")) return;
            var result = await services.OnboardingImport.ImportAsync(package);
            selectedProjectId = result.ImportedProjectId;
            await RefreshProjectsAsync();
            MessageBox.Show(this, "Project imported with a new identity.");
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
        var databasePath = new TextBox
        {
            Text = services.DatabasePath,
            ReadOnly = true,
            Width = 680,
            Font = UiTheme.Mono(9f),
            AccessibleName = "Local database location"
        };
        var dbFrame = UiTheme.InputFrame(databasePath, "Backup");
        dbFrame.Width = 700;
        localContent.Controls.Add(dbFrame);
        localContent.Controls.Add(Action("Create backup", () => RunAsync(BackupAsync), ButtonVariant.Primary, "Backup"));
        localContent.SizeChanged += (_, _) => dbFrame.Width = Math.Max(260, localContent.ClientSize.Width - 16);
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
        Button restoreButton = null!;
        restoreButtons.Controls.Add(Action("Choose backup to review", () => RunAsync(ChooseBackupAsync), ButtonVariant.Secondary, "Open"));
        restoreButton = Action("Restore database", () => RunAsync(RestoreAsync), ButtonVariant.Primary, "Restore");
        restoreButton.Enabled = false;
        restoreButtons.Controls.Add(restoreButton);
        restoreContent.Controls.Add(restoreButtons);
        restoreCard.Controls.Add(restoreContent);
        root.Controls.Add(restoreCard);

        // 3. Optional OpenAI settings card
        var aiCard = UiTheme.Card(new Padding(20), accentStripe: p.AiAccent);
        aiCard.Height = 196;
        var aiContent = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, BackColor = p.Surface };
        aiContent.Controls.Add(ToolHeading("Optional OpenAI settings"));
        aiContent.Controls.Add(ToolNote("Offline drafting and local Ollama analysis work without any API key. If configured, your key is stored encrypted in Windows Credential Manager."));
        var aiButtons = new FlowLayoutPanel { FlowDirection = FlowDirection.LeftToRight, WrapContents = true, AutoSize = true, BackColor = p.Surface, Margin = new Padding(0, 6, 0, 0) };
        aiButtons.Controls.Add(Action("Manage API key", () => RunAsync(SaveKeyAsync), ButtonVariant.Ai, "Key"));
        aiButtons.Controls.Add(Action("Remove API key", () => RunAsync(DeleteKeyAsync), ButtonVariant.Danger, "Archive"));
        aiContent.Controls.Add(aiButtons);
        aiCard.Controls.Add(aiContent);
        root.Controls.Add(aiCard);

        Render(page, root);
        await Task.CompletedTask;

        async Task BackupAsync()
        {
            using var dialog = new SaveFileDialog { Filter = "Project Brain backup (*.bak)|*.bak", FileName = $"project-brain-{DateTime.Now:yyyyMMdd-HHmmss}.bak" };
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            var result = await services.Recovery.CreateBackupAsync(dialog.FileName);
            MessageBox.Show(this, $"Backup created ({result.Length:N0} bytes).");
        }
        Task ChooseBackupAsync()
        {
            using var dialog = new OpenFileDialog { Filter = "Project Brain backup (*.bak)|*.bak", CheckFileExists = true };
            if (dialog.ShowDialog(this) == DialogResult.OK)
            {
                selectedBackup = dialog.FileName;
                selectedFileBadge.Text = $"Selected: {Path.GetFileName(selectedBackup)}";
                if (selectedFileBadge is ModernBadge badge)
                {
                    badge.PillFill = p.SuccessSoft;
                    badge.PillText = p.Success;
                    badge.ShowDot = true;
                    badge.Invalidate();
                }
                restoreButton.Enabled = true;
            }
            return Task.CompletedTask;
        }
        async Task RestoreAsync()
        {
            if (selectedBackup is null) throw new InvalidOperationException("Choose a backup file first.");
            if (!Confirm($"Restore database from '{Path.GetFileName(selectedBackup)}'? The current database will be replaced after validation and a safety backup will be created first. Unsaved work may be lost.")) return;
            var result = await services.Recovery.RestoreAsync(selectedBackup);
            selectedProjectId = null;
            await RefreshProjectsAsync();
            MessageBox.Show(this, $"Restore complete. Safety backup: {result.SafetyBackupPath}");
        }
        async Task SaveKeyAsync()
        {
            using var dialog = new EntryDialog("OpenAI key", ("API key", "", false));
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            await services.CredentialStore.SaveAsync(dialog.Value("API key"));
            MessageBox.Show(this, "API key stored in Windows Credential Manager.");
        }
        async Task DeleteKeyAsync()
        {
            if (!Confirm("Remove the saved OpenAI API key?")) return;
            await services.CredentialStore.DeleteAsync();
            MessageBox.Show(this, "API key removed.");
        }
    }
}
