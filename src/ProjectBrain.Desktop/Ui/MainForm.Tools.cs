using ProjectBrain.Application.AI;
using ProjectBrain.Application.Onboarding;
using ProjectBrain.Application.Prompts;

namespace ProjectBrain.Desktop.Ui;

public sealed partial class MainForm
{
    private async Task ShowPromptsAsync()
    {
        var page = Page("Prompt generator");
        if (selectedProjectId is null) { Render(page, Empty("Select a project to generate a prompt.")); return; }
        var projectId = RequireProject();
        var panel = new Panel { Dock = DockStyle.Fill };
        var editor = new RichTextBox { Dock = DockStyle.Fill, Font = new Font("Consolas", 10), AccessibleName = "Prompt draft" };
        var instructions = new TextBox { Width = 230, PlaceholderText = "Additional instructions", AccessibleName = "Additional instructions" };
        var type = new ComboBox { Width = 110, DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = "Prompt type" };
        type.Items.AddRange(Enum.GetNames<PromptType>());
        type.SelectedIndex = 0;
        var model = new TextBox { Width = 130, Text = "gpt-4.1-mini", AccessibleName = "OpenAI model" };
        PromptDraft? draft = null;
        var toolbar = Toolbar();
        toolbar.Controls.Add(new Label { Text = "Context: up to 50 tasks and 10 knowledge entries", AutoSize = true, Margin = new Padding(0, 9, 8, 0) });
        toolbar.Controls.Add(type);
        toolbar.Controls.Add(instructions);
        toolbar.Controls.Add(Action("Generate offline", () => RunAsync(GenerateAsync)));
        toolbar.Controls.Add(Action("Copy", () => RunAsync(() =>
        {
            if (string.IsNullOrWhiteSpace(editor.Text)) throw new InvalidOperationException("Generate or enter a prompt first.");
            Clipboard.SetText(editor.Text);
            return Task.CompletedTask;
        })));
        toolbar.Controls.Add(model);
        toolbar.Controls.Add(Action("Improve with OpenAI", () => RunAsync(EnhanceAsync)));
        panel.Controls.Add(editor);
        Render(page, panel, toolbar);
        await Task.CompletedTask;

        async Task GenerateAsync()
        {
            var project = await services.Projects.GetAsync(projectId);
            var tasks = await services.Planning.ListTasksAsync(projectId, limit: 50);
            var knowledge = await services.Knowledge.SearchKnowledgeAsync(projectId, null);
            var context = knowledge.Take(10).Select(item => new PromptContextItem("Knowledge entry", item.Title, item.Content)).ToArray();
            draft = OfflinePromptGenerator.Generate(new PromptDraftRequest(projectId, project.Name, project.Description,
                Enum.Parse<PromptType>(type.SelectedItem!.ToString()!), tasks, context, instructions.Text));
            if (!IsCurrent(page, projectId)) return;
            editor.Text = draft.Content;
            if (draft.RequiresReview) MessageBox.Show(this, "Potential secrets were redacted. Review the prompt before using it.");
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
            if (!Confirm("Send the visible prompt and selected project context to OpenAI? This requires your API key and an internet connection.")) return;
            draft = new PromptDraft(editor.Text, []);
            var result = await services.AiEnhancer.EnhanceAsync(new AiPromptEnhancementRequest(draft, model.Text.Trim(), ContextApproved: true));
            if (!IsCurrent(page, projectId)) return;
            editor.Text = result.Content;
        }
    }

    private async Task ShowOnboardingAsync()
    {
        var page = Page("Onboarding");
        var projectId = selectedProjectId;
        var preview = new RichTextBox { Dock = DockStyle.Fill, ReadOnly = true, Font = new Font("Consolas", 10), AccessibleName = "Project brief preview" };
        var toolbar = Toolbar();
        if (projectId.HasValue)
        {
            toolbar.Controls.Add(Action("Generate brief", () => RunAsync(BriefAsync)));
            toolbar.Controls.Add(Action("Save brief", () => RunAsync(SaveBriefAsync)));
            toolbar.Controls.Add(Action("Export project", () => RunAsync(ExportAsync)));
        }
        toolbar.Controls.Add(Action("Import project", () => RunAsync(ImportAsync)));
        if (!projectId.HasValue) preview.Text = "Import a project, or create one to generate a brief and export.";
        Render(page, preview, toolbar);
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
            if (string.IsNullOrWhiteSpace(preview.Text)) await BriefAsync();
            using var dialog = new SaveFileDialog { Filter = "Markdown (*.md)|*.md", FileName = "project-brief.md" };
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            await File.WriteAllTextAsync(dialog.FileName, preview.Text);
        }
        async Task ExportAsync()
        {
            var export = await services.BuildExportAsync(projectId!.Value);
            if (!IsCurrent(page, projectId.Value)) return;
            if (export.RequiresReview && !Confirm("Export redacted potential secrets? Review the resulting file before sharing.")) return;
            using var dialog = new SaveFileDialog { Filter = "Project Brain JSON (*.json)|*.json", FileName = "project-brain-export.json" };
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            await services.OnboardingCodec.WriteAsync(export.Package, dialog.FileName);
            MessageBox.Show(this, "Project export saved. Review it before sharing.");
        }
        async Task ImportAsync()
        {
            using var dialog = new OpenFileDialog { Filter = "Project Brain JSON (*.json)|*.json", CheckFileExists = true };
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            var package = await services.OnboardingCodec.ReadAsync(dialog.FileName);
            var findings = OnboardingPackageValidator.Validate(package);
            if (findings.Count > 0) throw new InvalidDataException("Import contains potential secrets. Sanitize the file before importing.");
            if (!Confirm($"Import '{package.Project.Name}' as an independent new project?")) return;
            var result = await services.OnboardingImport.ImportAsync(package);
            selectedProjectId = result.ImportedProjectId;
            await RefreshProjectsAsync();
            MessageBox.Show(this, "Project imported with a new identity.");
        }
    }

    private async Task ShowSettingsAsync()
    {
        var page = Page("Backup & settings");
        var text = new RichTextBox
        {
            Dock = DockStyle.Fill,
            ReadOnly = true,
            BorderStyle = BorderStyle.None,
            BackColor = page.BackColor,
            Text = $"Local data: {services.DatabasePath}\n\nBackups are stored at the location you choose. " +
                   "Restoring replaces the local database only after validation and creates a safety backup.\n\n" +
                   "The OpenAI key is stored in Windows Credential Manager. Local prompts work without a key.",
            AccessibleName = "Application settings and data location"
        };
        var toolbar = Toolbar();
        toolbar.Controls.Add(Action("Create backup", () => RunAsync(BackupAsync)));
        toolbar.Controls.Add(Action("Restore backup", () => RunAsync(RestoreAsync)));
        toolbar.Controls.Add(Action("Set OpenAI key", () => RunAsync(SaveKeyAsync)));
        toolbar.Controls.Add(Action("Remove OpenAI key", () => RunAsync(DeleteKeyAsync)));
        Render(page, text, toolbar);
        await Task.CompletedTask;

        async Task BackupAsync()
        {
            using var dialog = new SaveFileDialog { Filter = "Project Brain backup (*.bak)|*.bak", FileName = $"project-brain-{DateTime.Now:yyyyMMdd-HHmmss}.bak" };
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            var result = await services.Recovery.CreateBackupAsync(dialog.FileName);
            MessageBox.Show(this, $"Backup created ({result.Length:N0} bytes).");
        }
        async Task RestoreAsync()
        {
            using var dialog = new OpenFileDialog { Filter = "Project Brain backup (*.bak)|*.bak", CheckFileExists = true };
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            if (!Confirm("Restore this backup? The current database will be replaced after validation. A safety backup will be created.")) return;
            var result = await services.Recovery.RestoreAsync(dialog.FileName);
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
