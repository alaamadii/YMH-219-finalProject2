using System.Drawing;
using DevExpress.Utils;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using DevExpress.XtraTab;
using ProjectBrain.Application.Folders;
using ProjectBrain.Application.Projects;
using ProjectBrain.Application.Prompts;
using ProjectBrain.Desktop.Ui.Controls;
using ProjectBrain.Desktop.Ui.Theming;

namespace ProjectBrain.Desktop.Ui;

public sealed partial class MainForm
{
    private (Guid Project, string Task)? requestedPrompt;
    private bool openingFolder;
    private string PreferencesDirectory => services.DatabasePath + ".workspace";
    private FolderBindingStore Bindings => new(PreferencesDirectory);

    private Guid? ReadLastProject()
    {
        var path = Path.Combine(PreferencesDirectory, "last-project");
        try { return File.Exists(path) && Guid.TryParse(File.ReadAllText(path), out var id) ? id : null; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return null; }
    }

    private void RememberProject()
    {
        if (selectedProjectId is not Guid id) return;
        try
        {
            Directory.CreateDirectory(PreferencesDirectory);
            File.WriteAllText(Path.Combine(PreferencesDirectory, "last-project"), id.ToString());
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            statusItem.Caption = "Could not save the startup project preference.";
        }
    }

    private Task OpenWorkspaceFolderAsync() => ChooseWorkspaceFolderAsync(null);

    private async Task ChooseWorkspaceFolderAsync(Guid? attachTo)
    {
        if (openingFolder) return;
        using var picker = new XtraFolderBrowserDialog { Description = "Choose the root folder of your project" };
        if (picker.ShowDialog(this) != DialogResult.OK) return;
        openingFolder = true;
        try
        {
            var folder = picker.SelectedPath;
            selectedProjectId = await Bindings.ResolveAsync(folder, async existing =>
            {
                if (existing.HasValue)
                {
                    try
                    {
                        await services.Projects.GetAsync(existing.Value);
                        if (attachTo.HasValue && attachTo != existing)
                            throw new InvalidOperationException("This folder belongs to another project. Use Open folder to switch to it.");
                        return existing.Value;
                    }
                    catch (ProjectNotFoundException) { /* A restored database can have different project IDs. */ }
                }
                if (attachTo.HasValue) return attachTo.Value;
                var name = new DirectoryInfo(folder).Name;
                if (name.Length == 0) name = "Workspace";
                return (await services.Projects.CreateAsync(name[..Math.Min(name.Length, 120)])).Id;
            });
            if (File.Exists(PauseFile(selectedProjectId.Value))) File.Delete(PauseFile(selectedProjectId.Value));
            await RefreshProjectsAsync();
            tabs.SelectedTabPage = Page("Workspace");
        }
        finally { openingFolder = false; }
    }

    private string PauseFile(Guid projectId) => Path.Combine(PreferencesDirectory, $"pause-scan-{projectId:N}");

    private async Task SetScanningAsync(Guid projectId, bool enabled)
    {
        var path = PauseFile(projectId);
        if (enabled) File.Delete(path);
        else
        {
            Directory.CreateDirectory(PreferencesDirectory);
            await File.WriteAllTextAsync(path, "paused");
        }
        if (selectedProjectId == projectId) await RefreshCurrentPageAsync();
    }

    private string? LinkedFolder(Guid projectId)
    {
        if (File.Exists(PauseFile(projectId))) return null;
        try { return Bindings.GetFolder(projectId); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or System.Text.Json.JsonException)
        {
            // Optional folder metadata must never prevent opening the SQLite project.
            return null;
        }
    }

    private async Task<FolderAnalysis?> GetFolderAnalysisAsync(Guid projectId)
    {
        var folder = LinkedFolder(projectId);
        if (folder is null) return null;
        if (!Directory.Exists(folder))
            return new(folder, "Unavailable", [], [], [], ["Folder unavailable. Reconnect its new location to resume scanning."]);
        try { return await Task.Run(() => ProjectFolderScanner.Scan(folder)); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            return new(folder, "Unavailable", [], [], [], ["Folder scan unavailable. Your saved project is still accessible."]);
        }
    }

    private string? ReadPreferredOllamaModel()
    {
        var path = Path.Combine(PreferencesDirectory, "ollama-model");
        try
        {
            if (!File.Exists(path)) return null;
            var value = File.ReadAllText(path).Trim();
            return string.IsNullOrWhiteSpace(value) ? null : value;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return null; }
    }

    private void SavePreferredOllamaModel(string? model)
    {
        if (string.IsNullOrWhiteSpace(model)) return;
        try
        {
            Directory.CreateDirectory(PreferencesDirectory);
            File.WriteAllText(Path.Combine(PreferencesDirectory, "ollama-model"), model.Trim());
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            statusItem.Caption = "Could not save the Ollama model preference.";
        }
    }

    private async Task QuickSyncFromFolderAsync(Guid id, FolderAnalysis scan, XtraTabPage page)
    {
        var project = await services.Projects.GetAsync(id);
        var currentPhase = await services.Phases.GetAsync(id);
        var existingTasks = await ReadPagesAsync(offset => services.Planning.ListTasksAsync(id, 100, offset));
        var existingMilestones = await ReadPagesAsync(offset => services.Planning.ListMilestonesAsync(id, 100, offset));
        if (!IsCurrent(page, id)) return;

        var report = ProjectBrain.Infrastructure.AI.OllamaProjectAnalyst.BuildDeterministicReport(
            project.Name,
            scan,
            existingTasks,
            existingMilestones);

        var selection = new ProjectIntelligenceSelection(
            report,
            report.Milestones.Where(m => m.SelectedByDefault).ToArray(),
            report.Tasks.Where(t => t.SelectedByDefault).ToArray(),
            report.Decisions.Where(d => d.SelectedByDefault).ToArray(),
            report.KnowledgeNotes.Where(k => k.SelectedByDefault).ToArray(),
            UpdateProjectPurpose: string.IsNullOrWhiteSpace(project.Description) && !string.IsNullOrWhiteSpace(report.ProjectPurpose),
            UpdateDevelopmentPhase: report.RecommendedPhase != ProjectBrain.Domain.Projects.ProjectDevelopmentPhase.Unknown && report.RecommendedPhase != currentPhase.Phase,
            SaveSummaryNote: true);

        var summary = await ApplyIntelligenceSelectionAsync(id, scan, selection);
        if (IsCurrent(page, id)) await RefreshProjectsAsync();
        XtraMessageBox.Show(this, summary, "Quick Sync Complete", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private async Task AnalyzeFolderAsync(Guid id, FolderAnalysis scan, XtraTabPage page)
    {
        var project = await services.Projects.GetAsync(id);
        var currentPhase = await services.Phases.GetAsync(id);
        var existingTasks = await ReadPagesAsync(offset => services.Planning.ListTasksAsync(id, 100, offset));
        var existingMilestones = await ReadPagesAsync(offset => services.Planning.ListMilestonesAsync(id, 100, offset));

        // Probe local Ollama models quickly (1.5s cap) so the dialog ALWAYS opens instantaneously
        IReadOnlyList<string> installedModels;
        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(1500));
            installedModels = await services.ProjectAnalyst.ListInstalledModelsAsync(cts.Token);
        }
        catch (OperationCanceledException)
        {
            installedModels = [];
        }

        var preferredModel = ReadPreferredOllamaModel();
        if (!IsCurrent(page, id)) return;

        // Open immediately with fast Deep Scan results; user can apply right away OR click 'Enhance with Ollama'
        var initialReport = await services.ProjectAnalyst.AnalyzeProjectAsync(
            project.Name,
            scan,
            existingTasks,
            existingMilestones,
            preferredModel,
            useLocalAi: false);
        if (!IsCurrent(page, id)) return;

        using var dialog = new ProjectIntelligenceDialog(
            project.Name,
            project.Description,
            currentPhase.Phase,
            initialReport,
            installedModels,
            preferredModel ?? (installedModels.Count > 0 ? installedModels[0] : null),
            async (chosenModel, useAi) =>
            {
                if (!string.IsNullOrWhiteSpace(chosenModel)) SavePreferredOllamaModel(chosenModel);
                var freshTasks = await ReadPagesAsync(offset => services.Planning.ListTasksAsync(id, 100, offset));
                var freshMilestones = await ReadPagesAsync(offset => services.Planning.ListMilestonesAsync(id, 100, offset));
                return await services.ProjectAnalyst.AnalyzeProjectAsync(project.Name, scan, freshTasks, freshMilestones, chosenModel, useAi);
            });

        var dialogResult = dialog.ShowDialog(this);
        if (dialogResult == DialogResult.Retry && dialog.RequestedCodePrompt is { } codeReq)
        {
            requestedPrompt = (id, codeReq.TaskTitle);
            if (!string.IsNullOrWhiteSpace(codeReq.ImplementationHint))
                promptAdditionalInstructions = codeReq.ImplementationHint;
            tabs.SelectedTabPage = Page("Prompt generator");
            return;
        }
        if (dialogResult != DialogResult.OK) return;
        if (!string.IsNullOrWhiteSpace(dialog.SelectedModel))
            SavePreferredOllamaModel(dialog.SelectedModel);

        var selection = dialog.BuildSelection();
        var summary = await ApplyIntelligenceSelectionAsync(id, scan, selection);
        if (IsCurrent(page, id)) await RefreshProjectsAsync();
        XtraMessageBox.Show(this, summary, "Project Intelligence Applied", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private async Task<string> ApplyIntelligenceSelectionAsync(Guid projectId, FolderAnalysis scan, ProjectIntelligenceSelection selection)
    {
        var project = await services.Projects.GetAsync(projectId);
        var purposeUpdated = false;
        if (selection.UpdateProjectPurpose && !string.IsNullOrWhiteSpace(selection.Report.ProjectPurpose))
        {
            project = await services.Projects.UpdateDetailsAsync(projectId, project.Revision, project.Name, selection.Report.ProjectPurpose);
            purposeUpdated = true;
        }
        if (project.Lifecycle == ProjectBrain.Domain.Projects.ProjectLifecycle.Planned &&
            (selection.SelectedTasks.Count > 0 || selection.SelectedMilestones.Count > 0))
        {
            project = await services.Projects.ChangeLifecycleAsync(projectId, project.Revision, ProjectBrain.Domain.Projects.ProjectLifecycle.Active);
        }

        // 1. Create selected Milestones and index all project milestones by title
        var existingMilestones = await ReadPagesAsync(offset => services.Planning.ListMilestonesAsync(projectId, 100, offset));
        var milestoneMap = new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase);
        foreach (var existingMs in existingMilestones)
            milestoneMap[existingMs.Title] = existingMs.Id;

        var createdMilestones = 0;
        foreach (var ms in selection.SelectedMilestones)
        {
            if (milestoneMap.ContainsKey(ms.Title)) continue;
            var createdMs = await services.Planning.CreateMilestoneAsync(projectId, ms.Title, ms.Description);
            if (ms.Status == ProjectBrain.Domain.Planning.MilestoneStatus.InProgress)
                await services.Planning.ChangeMilestoneStatusAsync(projectId, createdMs.Id, createdMs.Revision, ProjectBrain.Domain.Planning.MilestoneStatus.InProgress);
            else if (ms.Status == ProjectBrain.Domain.Planning.MilestoneStatus.Completed)
            {
                var inProgressMs = await services.Planning.ChangeMilestoneStatusAsync(projectId, createdMs.Id, createdMs.Revision, ProjectBrain.Domain.Planning.MilestoneStatus.InProgress);
                await services.Planning.ChangeMilestoneStatusAsync(projectId, inProgressMs.Id, inProgressMs.Revision, ProjectBrain.Domain.Planning.MilestoneStatus.Completed);
            }
            milestoneMap[createdMs.Title] = createdMs.Id;
            createdMilestones++;
        }

        // 2. Create selected Tasks and link them to matching milestones
        var existingTasks = await ReadPagesAsync(offset => services.Planning.ListTasksAsync(projectId, 100, offset));
        var createdTasks = 0;
        foreach (var item in selection.SelectedTasks)
        {
            if (existingTasks.Any(t => string.Equals(t.Title, item.Title, StringComparison.OrdinalIgnoreCase)))
                continue;

            Guid? milestoneId = null;
            if (!string.IsNullOrWhiteSpace(item.MilestoneTitle) && milestoneMap.TryGetValue(item.MilestoneTitle, out var exactMsId))
                milestoneId = exactMsId;
            else if (!string.IsNullOrWhiteSpace(item.MilestoneTitle))
            {
                var partial = milestoneMap.FirstOrDefault(kv =>
                    kv.Key.Contains(item.MilestoneTitle, StringComparison.OrdinalIgnoreCase) ||
                    item.MilestoneTitle.Contains(kv.Key, StringComparison.OrdinalIgnoreCase));
                if (partial.Value != Guid.Empty) milestoneId = partial.Value;
            }

            var hintSuffix = string.IsNullOrWhiteSpace(item.ImplementationHint)
                ? string.Empty
                : $"\nImplementation hint: {item.ImplementationHint}";
            var description = $"{item.Description}{hintSuffix}\nSource: {item.Source}";
            var created = await services.Planning.CreateTaskAsync(projectId, item.Title, description, item.Priority, milestoneId: milestoneId);

            if (item.Category == ProjectBrain.Application.AI.IntelligenceTaskCategory.Current)
            {
                await services.Planning.ChangeTaskStatusAsync(projectId, created.Id, created.Revision, ProjectBrain.Domain.Planning.TaskStatus.InProgress, null);
            }
            else if (item.Category == ProjectBrain.Application.AI.IntelligenceTaskCategory.Completed)
            {
                var inProgress = await services.Planning.ChangeTaskStatusAsync(projectId, created.Id, created.Revision, ProjectBrain.Domain.Planning.TaskStatus.InProgress, null);
                await services.Planning.ChangeTaskStatusAsync(projectId, inProgress.Id, inProgress.Revision, ProjectBrain.Domain.Planning.TaskStatus.Completed, null);
            }
            else if (item.Category == ProjectBrain.Application.AI.IntelligenceTaskCategory.Blocked)
            {
                var reason = string.IsNullOrWhiteSpace(item.Description) ? $"Blocked ({item.Source})" : item.Description;
                await services.Planning.ChangeTaskStatusAsync(projectId, created.Id, created.Revision, ProjectBrain.Domain.Planning.TaskStatus.Blocked, reason);
            }

            createdTasks++;
        }

        // 3. Update Development Phase step-by-step
        var phaseUpdated = false;
        if (selection.UpdateDevelopmentPhase && selection.Report.RecommendedPhase != ProjectBrain.Domain.Projects.ProjectDevelopmentPhase.Unknown)
        {
            var phaseState = await services.Phases.GetAsync(projectId);
            var target = selection.Report.RecommendedPhase;
            while (phaseState.Phase != target)
            {
                var step = target > phaseState.Phase
                    ? (ProjectBrain.Domain.Projects.ProjectDevelopmentPhase)((int)phaseState.Phase + 1)
                    : (ProjectBrain.Domain.Projects.ProjectDevelopmentPhase)((int)phaseState.Phase - 1);
                phaseState = await services.Phases.ChangeAsync(projectId, phaseState.Revision, step);
                phaseUpdated = true;
            }
        }

        // 4. Create selected Technical Decisions (deduplicated against existing project decisions)
        var existingDecisions = await services.Knowledge.SearchDecisionsAsync(projectId, null, 100, 0);
        var createdDecisions = 0;
        foreach (var decision in selection.SelectedDecisions)
        {
            if (existingDecisions.Any(d => string.Equals(d.Title, decision.Title, StringComparison.OrdinalIgnoreCase)))
                continue;
            var createdDec = await services.Knowledge.CreateDecisionAsync(
                projectId,
                decision.Title,
                decision.Context,
                decision.Rationale,
                "Extracted from repository documentation and codebase analysis.",
                $"Source: {decision.Source}");
            if (decision.AcceptOnSync)
                await services.Knowledge.ChangeDecisionStatusAsync(projectId, createdDec.Id, createdDec.Revision, ProjectBrain.Domain.Knowledge.DecisionStatus.Accepted);
            createdDecisions++;
        }

        // 5. Save selected Knowledge Notes (deduplicated by title)
        var existingNotes = await services.Knowledge.SearchKnowledgeAsync(projectId, null, 100, 0);
        var createdNotes = 0;
        foreach (var note in selection.SelectedKnowledgeNotes)
        {
            if (existingNotes.Any(n => string.Equals(n.Title, note.Title, StringComparison.OrdinalIgnoreCase)))
                continue;
            await services.Knowledge.CreateKnowledgeAsync(projectId, note.Title, $"{note.Content}\n\nSource: {note.Source}");
            createdNotes++;
        }

        // 6. Save Executive Summary & Codebase Architecture Overview Note
        if (selection.SaveSummaryNote && !string.IsNullOrWhiteSpace(selection.Report.ExecutiveSummary))
        {
            var modulesSummary = scan.Modules.Count > 0
                ? "\nModules:\n" + string.Join("\n", scan.Modules.Take(6).Select(m => $"- {m.Name} ({m.RootPath}, {m.FileCount} files)"))
                : string.Empty;
            var noteBody = $"{selection.Report.ExecutiveSummary}\n\n" +
                $"Provider: {selection.Report.Provider} ({selection.Report.Model})\n" +
                $"Recommended phase: {selection.Report.RecommendedPhase} — {selection.Report.PhaseReason}\n" +
                $"Documentation health: {selection.Report.DocumentationHealth.Score}% ({selection.Report.DocumentationHealth.Confidence})\n" +
                (selection.Report.TechStack.Count > 0 ? $"Tech stack: {string.Join(", ", selection.Report.TechStack)}" : string.Empty) +
                modulesSummary;
            await services.Knowledge.CreateKnowledgeAsync(projectId, "Note / AI Project Intelligence", noteBody);
        }

        return $"Synced project intelligence:\n" +
            $"• Project purpose: {(purposeUpdated ? "updated" : "unchanged")}\n" +
            $"• {createdMilestones} milestone(s) added\n" +
            $"• {createdTasks} task(s) added to your board\n" +
            $"• {createdDecisions} technical decision(s) recorded\n" +
            $"• {createdNotes} architecture/setup knowledge note(s) saved\n" +
            $"• Development phase: {(phaseUpdated ? $"updated to {selection.Report.RecommendedPhase}" : "unchanged")}\n" +
            $"• Summary note: {(selection.SaveSummaryNote ? "saved" : "skipped")}";
    }

    private async Task ImportConversationAsync(Guid projectId)
    {
        using var picker = new OpenFileDialog
        {
            Title = "Import one conversation",
            Filter = "Conversation (*.txt;*.md;*.json)|*.txt;*.md;*.json"
        };
        if (picker.ShowDialog(this) != DialogResult.OK) return;
        var file = new FileInfo(picker.FileName);
        if (file.Length > 4 * 1024 * 1024) throw new InvalidDataException("Choose one conversation under 4 MB.");
        var text = await File.ReadAllTextAsync(file.FullName);
        if (file.Extension.Equals(".json", StringComparison.OrdinalIgnoreCase))
            text = await Task.Run(() => ConversationMemory.Import(text));
        if (selectedProjectId != projectId) return;
        text = SecretRiskRedactor.Redact(text, "Imported conversation").Value;
        if (text.Length > 12000)
        {
            var summary = ConversationMemory.Summarize(text);
            text = $"[Long transcript: extracted notes and last 9000 characters only]\r\n{summary[..Math.Min(summary.Length, 2800)]}\r\n…{text[^9000..]}";
        }
        await CaptureMemoryAsync(projectId, true, Path.GetFileNameWithoutExtension(file.Name), text);
    }

    private async Task CaptureMemoryAsync(Guid projectId, bool conversation, string initialTitle = "", string initialBody = "")
    {
        var field = conversation ? "Conversation transcript (up to 12,000 characters)" : "Where you stopped and what comes next";
        using var dialog = new EntryDialog(conversation ? "Save conversation" : "Add session note",
            ("Title", initialTitle, false), (field, initialBody, true));
        var prefix = conversation ? "Conversation / " : "Note / ";
        while (dialog.ShowDialog(this) == DialogResult.OK)
        {
            var title = dialog.Value("Title");
            var body = dialog.Value(field);
            if (title.Length > 0 && prefix.Length + title.Length <= 160 && body.Length is > 0 and <= 12000)
            {
                await services.Knowledge.CreateKnowledgeAsync(projectId, prefix + title, body);
                break;
            }
            XtraMessageBox.Show(this, $"Enter a title of 1 to {160 - prefix.Length} characters and up to 12,000 characters of content.",
                "Review entry", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        if (selectedProjectId == projectId) await RefreshCurrentPageAsync();
    }

    private async Task AddSuggestedTaskAsync(Guid projectId, FolderInsight suggestion)
    {
        var existing = await ReadPagesAsync(offset => services.Planning.ListTasksAsync(projectId, 100, offset));
        if (existing.Any(task => string.Equals(task.Title, suggestion.Text, StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException("This task is already in your plan.");
        await services.Planning.CreateTaskAsync(projectId, suggestion.Text, $"Suggested from {suggestion.Source}");
        if (selectedProjectId == projectId) await RefreshCurrentPageAsync();
    }

    private async Task ShowWorkspaceAsync()
    {
        var page = Page("Workspace");
        if (selectedProjectId is not Guid id) { Render(page, Empty("Create or select a project.")); return; }
        var setup = await services.Setup.LoadSetupAsync(id);
        var paused = File.Exists(PauseFile(id));
        var scan = await GetFolderAnalysisAsync(id);
        var dashboard = await services.Dashboard.GetAsync(id);
        var notes = await services.Knowledge.RecentAsync(id, 4);
        var changes = scan != null && Directory.Exists(scan.Root)
            ? await Task.Run(() => WorkspaceChanges.CompareAndSave(scan, PreferencesDirectory, id)) : "";
        var board = await ReadPagesAsync(offset => services.Planning.ListTasksAsync(id, 100, offset));
        var decisions = await ReadPagesAsync(offset => services.Knowledge.SearchDecisionsAsync(id, null, 100, offset));
        if (!IsCurrent(page, id)) return;

        var p = UiTheme.Current;
        var showDocWarn = scan is not null && Directory.Exists(scan.Root) && scan.DocumentationHealth.NeedsAttention;
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = showDocWarn ? 5 : 4, ColumnCount = 1, BackColor = p.Canvas, Margin = Padding.Empty };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        if (showDocWarn) root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        // 1. Repository status banner
        var repoBar = UiTheme.Card(new Padding(14, 6, 14, 6), elevated: true);
        repoBar.Dock = DockStyle.Fill;
        repoBar.Margin = new Padding(0, 0, 0, 8);
        var repoLayout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1, BackColor = p.SurfaceElevated, Margin = Padding.Empty };
        repoLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 26));
        repoLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        repoLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        repoLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var folderPic = new PictureEdit
        {
            Image = UiTheme.IconImage("Projects", scan is null ? p.TextMuted : p.Accent, 16),
            Dock = DockStyle.Fill,
            Margin = Padding.Empty
        };
        folderPic.Properties.BorderStyle = BorderStyles.NoBorder;
        folderPic.Properties.SizeMode = PictureSizeMode.Clip;
        folderPic.Properties.ShowMenu = false;
        folderPic.Properties.ReadOnly = true;
        folderPic.Properties.Appearance.BackColor = p.SurfaceElevated;
        folderPic.Properties.Appearance.Options.UseBackColor = true;
        folderPic.Properties.AppearanceReadOnly.BackColor = p.SurfaceElevated;
        folderPic.Properties.AppearanceReadOnly.Options.UseBackColor = true;
        repoLayout.Controls.Add(folderPic, 0, 0);

        var repoPathLabel = new LabelControl
        {
            Text = scan is null ? $"{dashboard.Project.Name} · Local project" : scan.Root,
            Dock = DockStyle.Fill,
            AutoSizeMode = LabelAutoSizeMode.None,
            Margin = new Padding(6, 0, 8, 0)
        };
        repoPathLabel.Appearance.Font = scan is null ? UiTheme.Body(9f) : UiTheme.Mono(8.5f);
        repoPathLabel.Appearance.ForeColor = scan is null ? p.TextSecondary : p.TextPrimary;
        repoPathLabel.Appearance.TextOptions.VAlignment = VertAlignment.Center;
        repoPathLabel.Appearance.TextOptions.Trimming = Trimming.EllipsisCharacter;
        repoPathLabel.Appearance.Options.UseFont = true;
        repoPathLabel.Appearance.Options.UseForeColor = true;
        repoPathLabel.Appearance.Options.UseTextOptions = true;
        repoLayout.Controls.Add(repoPathLabel, 1, 0);

        var repoBadges = new FlowLayoutPanel
        {
            AutoSize = true,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            BackColor = p.SurfaceElevated,
            Margin = new Padding(4, 2, 0, 0)
        };
        if (scan is not null)
        {
            var dh = scan.DocumentationHealth;
            if (Directory.Exists(scan.Root))
            {
                var dhBg = dh.Confidence == UnderstandingConfidence.High ? p.SuccessSoft
                    : dh.Confidence == UnderstandingConfidence.Medium ? p.WarningSoft : p.DangerSoft;
                var dhFg = dh.Confidence == UnderstandingConfidence.High ? p.Success
                    : dh.Confidence == UnderstandingConfidence.Medium ? p.Warning : p.Danger;
                repoBadges.Controls.Add(UiTheme.Badge($"Docs {dh.Score}%", dhBg, dhFg, showDot: true));
            }
            if (scan.Git.IsGitRepository)
                repoBadges.Controls.Add(UiTheme.Badge($"git: {scan.Git.Branch}", p.InfoSoft, p.Info, showDot: true));
            repoBadges.Controls.Add(UiTheme.Badge($"{scan.CompletedItems.Count} done", p.SuccessSoft, p.Success));
            if (scan.CurrentItems.Count > 0 || scan.Git.PendingChangeCount > 0)
                repoBadges.Controls.Add(UiTheme.Badge($"{scan.CurrentItems.Count + scan.Git.PendingChangeCount} active", p.WarningSoft, p.Warning));
            repoBadges.Controls.Add(UiTheme.Badge($"{scan.NextSteps.Length} next", p.AccentSoft, p.Accent));
        }
        else
        {
            repoBadges.Controls.Add(UiTheme.Badge(paused ? "Scanning paused" : "Manual", p.AccentSoft, p.Accent, showDot: true));
        }
        repoLayout.Controls.Add(repoBadges, 2, 0);
        repoBar.Controls.Add(repoLayout);
        root.Controls.Add(repoBar, 0, 0);

        // 2. Action toolbar
        var actions = Toolbar();
        actions.Controls.Add(Action("Manage tasks", () => { SelectPage("Tasks & milestones"); return Task.CompletedTask; }, ButtonVariant.Primary, "Tasks"));
        actions.Controls.Add(Action("Open folder", () => RunAsync(OpenWorkspaceFolderAsync), ButtonVariant.Secondary, "Open"));
        if (paused)
            actions.Controls.Add(Action("Resume scanning", () => RunAsync(() => SetScanningAsync(id, true)), ButtonVariant.Secondary, "Refresh"));
        else if (scan is null || !Directory.Exists(scan.Root))
            actions.Controls.Add(Action("Link this project", () => RunAsync(() => ChooseWorkspaceFolderAsync(id)), ButtonVariant.Secondary, "Link"));
        else
            actions.Controls.Add(Action("Rescan", () => RunAsync(ShowWorkspaceAsync), ButtonVariant.Secondary, "Refresh"));
        if (scan is not null && Directory.Exists(scan.Root))
        {
            actions.Controls.Add(Action("Pause scanning", () => RunAsync(() => SetScanningAsync(id, false)), ButtonVariant.Secondary, "Folder"));
            actions.Controls.Add(Action("Smart Project Analysis", () => RunAsync(() => AnalyzeFolderAsync(id, scan, page)), ButtonVariant.Ai, "Ollama"));
            actions.Controls.Add(Action("Quick Sync", () => RunAsync(() => QuickSyncFromFolderAsync(id, scan, page)), ButtonVariant.Success, "Check"));
        }
        actions.Controls.Add(Action("Add note", () => RunAsync(() => CaptureMemoryAsync(id, false)), ButtonVariant.Secondary, "Add"));
        actions.Controls.Add(Action("Save conversation", () => RunAsync(() => CaptureMemoryAsync(id, true)), ButtonVariant.Secondary, "Conversation"));
        actions.Controls.Add(Action("Import chat", () => RunAsync(() => ImportConversationAsync(id)), ButtonVariant.Secondary, "Open"));
        root.Controls.Add(actions, 0, 1);

        var nextRowIndex = 2;
        if (showDocWarn && scan is not null)
        {
            var warnAccent = scan.DocumentationHealth.Confidence == UnderstandingConfidence.Low ? p.Danger : p.Warning;
            var warnCard = UiTheme.Card(new Padding(14, 10, 14, 10), accentStripe: warnAccent, elevated: true);
            warnCard.Dock = DockStyle.Fill;
            warnCard.AutoSize = true;
            warnCard.Margin = new Padding(0, 0, 0, 10);

            var warnGrid = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                ColumnCount = 2,
                RowCount = 1,
                BackColor = p.SurfaceElevated,
                Margin = Padding.Empty
            };
            warnGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            warnGrid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

            var warnMsg = new LabelControl
            {
                Text = scan.DocumentationHealth.SummaryWarning,
                AutoSizeMode = LabelAutoSizeMode.Vertical,
                Dock = DockStyle.Fill,
                UseMnemonic = false,
                Margin = new Padding(0, 2, 12, 2)
            };
            warnMsg.Appearance.Font = UiTheme.Body(8.8f, FontStyle.Bold);
            warnMsg.Appearance.ForeColor = warnAccent;
            warnMsg.Appearance.TextOptions.HotkeyPrefix = HKeyPrefix.None;
            warnMsg.Appearance.TextOptions.WordWrap = WordWrap.Wrap;
            warnMsg.Appearance.Options.UseFont = true;
            warnMsg.Appearance.Options.UseForeColor = true;
            warnMsg.Appearance.Options.UseTextOptions = true;
            warnGrid.Controls.Add(warnMsg, 0, 0);

            var copyDocBtn = UiTheme.Button("Copy doc-completion prompt", ButtonVariant.Secondary, "Copy", compact: true);
            copyDocBtn.Anchor = AnchorStyles.Right;
            copyDocBtn.Margin = Padding.Empty;
            copyDocBtn.Click += (_, _) =>
            {
                Clipboard.SetText(scan.DocumentationHealth.DocCompletionPrompt);
                statusItem.Caption = "Copied doc-completion prompt — paste it into Codex or Ollama to complete missing docs/ files.";
                XtraMessageBox.Show(
                    this,
                    "A targeted documentation-completion prompt was copied to your clipboard.\n\nPaste it into Codex, Ollama, or ChatGPT to generate/complete the missing files in docs/ and README.md, then click Rescan.",
                    "Documentation Completion Prompt Copied",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
            };
            warnGrid.Controls.Add(copyDocBtn, 1, 0);
            warnCard.Controls.Add(warnGrid);
            root.Controls.Add(warnCard, 0, nextRowIndex++);
        }

        // 3. Next task spotlight card
        var focus = UiTheme.Card(new Padding(18, 14, 18, 14), accentStripe: p.Accent);
        focus.Dock = DockStyle.Fill;
        focus.AutoSize = true;
        focus.Margin = new Padding(0, 2, 0, 14);

        var focusLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            ColumnCount = 1,
            RowCount = 3,
            BackColor = p.Surface,
            Margin = Padding.Empty
        };
        focusLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        focusLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        focusLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
        focusLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var focusHeader = new FlowLayoutPanel
        {
            AutoSize = true,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            BackColor = p.Surface,
            Margin = new Padding(0, 0, 0, 8)
        };
        var nextTaskHeading = new LabelControl
        {
            Text = "Next task",
            Margin = new Padding(0, 2, 10, 0)
        };
        nextTaskHeading.Appearance.Font = UiTheme.Heading(12.5f);
        nextTaskHeading.Appearance.ForeColor = p.TextPrimary;
        nextTaskHeading.Appearance.Options.UseFont = true;
        nextTaskHeading.Appearance.Options.UseForeColor = true;
        focusHeader.Controls.Add(nextTaskHeading);
        focusHeader.Controls.Add(UiTheme.Badge($"Phase: {dashboard.DevelopmentPhase}", p.AccentSoft, p.Accent, showDot: true));
        focusLayout.Controls.Add(focusHeader, 0, 0);

        var actionRow = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 1,
            BackColor = p.Surface,
            Margin = Padding.Empty
        };
        actionRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        actionRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        actionRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        var choices = UiTheme.ComboBox("Recommended task", dropDownWidth: 520);
        choices.Dock = DockStyle.Fill;
        choices.Margin = new Padding(0, 2, 10, 2);
        var suggestions = (scan?.CurrentItems ?? [])
            .Concat(notes.OrderByDescending(n => n.UpdatedAtUtc)
                .SelectMany(n => ConversationMemory.NextActions(n.Content).Select(text => new FolderInsight(text, n.Title))))
            .Concat(scan?.NextSteps ?? []).DistinctBy(i => i.Text, StringComparer.OrdinalIgnoreCase).ToArray();
        foreach (var title in dashboard.NextActions.Select(action => action.Title)
            .Concat(suggestions.Select(step => step.Text)).Distinct(StringComparer.OrdinalIgnoreCase))
            choices.Properties.Items.Add(title);
        var hasTask = choices.Properties.Items.Count > 0;
        if (hasTask) choices.SelectedIndex = 0;
        else choices.Properties.Items.Add("Choose a task or enter an objective in Codex prompts.");
        if (choices.SelectedIndex < 0) choices.SelectedIndex = 0;
        actionRow.Controls.Add(choices, 0, 0);

        var draft = UiTheme.Button("Draft Codex prompt", ButtonVariant.Primary, "Prompt");
        if (!hasTask) draft.Text = "Open prompts";
        draft.Margin = new Padding(0, 2, 8, 2);
        draft.Click += (_, _) =>
        {
            if (hasTask) requestedPrompt = (id, choices.SelectedItem?.ToString() ?? "");
            tabs.SelectedTabPage = Page("Prompt generator");
        };
        actionRow.Controls.Add(draft, 1, 0);

        if (suggestions.Length > 0)
        {
            var addTask = UiTheme.Button("Add to tasks", ButtonVariant.Secondary, "Add");
            addTask.Margin = new Padding(0, 2, 0, 2);
            addTask.Click += async (_, _) => await RunAsync(async () =>
            {
                var suggestion = suggestions.FirstOrDefault(step => step.Text == choices.SelectedItem?.ToString());
                if (suggestion is null) throw new InvalidOperationException("Select a new suggestion from the project or session notes.");
                await AddSuggestedTaskAsync(id, suggestion);
            });
            actionRow.Controls.Add(addTask, 2, 0);
        }
        focusLayout.Controls.Add(actionRow, 0, 1);

        if (scan is not null)
        {
            var hints = new LabelControl
            {
                AutoSizeMode = LabelAutoSizeMode.Vertical,
                Width = 760,
                MaximumSize = new Size(920, 0),
                UseMnemonic = false,
                Margin = new Padding(2, 8, 0, 0)
            };
            hints.Appearance.Font = UiTheme.Mono(8.5f);
            hints.Appearance.ForeColor = p.TextMuted;
            hints.Appearance.Options.UseFont = true;
            hints.Appearance.Options.UseForeColor = true;
            void UpdateHints()
            {
                var task = choices.SelectedItem?.ToString() ?? "";
                var source = suggestions.FirstOrDefault(s => s.Text == task)?.Source;
                var paths = ProjectFolderScanner.SuggestedPaths(scan, task);
                var items = paths.Prepend(source).Where(path => !string.IsNullOrEmpty(path)).ToArray();
                hints.Text = items.Length == 0 ? "No matching source files suggested for this item." : "Source  ·  " + string.Join("   ·   ", items);
            }
            choices.SelectedIndexChanged += (_, _) => UpdateHints();
            UpdateHints();
            focusLayout.Controls.Add(hints, 0, 2);
        }

        focus.Controls.Add(focusLayout);
        root.Controls.Add(focus, 0, nextRowIndex++);

        // 4. DevExpress XtraTabControl sub-tabs
        var details = UiTheme.SubTabs();
        details.Dock = DockStyle.Fill;
        details.AccessibleName = "Workspace details";

        var handoff = SessionHandoff.Build(dashboard.Project.Name, dashboard.DevelopmentPhase.ToString(), scan, board,
            notes.OrderByDescending(n => n.UpdatedAtUtc).Select(n => new PromptContextItem("Session", n.Title, n.Content))
                .Concat(SessionHandoff.Decisions(decisions)));
        if (changes.Length > 0) handoff += Environment.NewLine + SecretRiskRedactor.Redact(changes, "Changes").Value;
        var lastNotes = notes.OrderByDescending(n => n.UpdatedAtUtc).Take(4)
            .Select(n => $"{n.Title}\r\n{ConversationMemory.Summarize(n.Content)}\r\n{n.Content[Math.Max(0, n.Content.Length - 500)..]}");
        var resumeBuilder = new System.Text.StringBuilder();
        var effectivePurpose = !string.IsNullOrWhiteSpace(dashboard.Project.Description)
            ? dashboard.Project.Description
            : scan?.DetectedPurpose ?? "No project purpose recorded yet.";
        if (changes.Length > 0) resumeBuilder.AppendLine(changes).AppendLine();
        resumeBuilder.AppendLine("PROJECT PURPOSE & OVERVIEW");
        resumeBuilder.AppendLine(effectivePurpose);
        resumeBuilder.AppendLine();
        resumeBuilder.AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"Tracked phase:      {dashboard.DevelopmentPhase}");
        resumeBuilder.AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"Documented phase:   {scan?.Phase ?? "Folder not linked"}");
        if (scan is not null && Directory.Exists(scan.Root))
        {
            if (scan.TechStack.Count > 0)
                resumeBuilder.AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"Tech stack:         {string.Join(", ", scan.TechStack)}");
            if (scan.EntryPoints.Count > 0)
                resumeBuilder.AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"Entry points:       {string.Join(", ", scan.EntryPoints.Take(6))}");
            if (scan.Git.IsGitRepository)
                resumeBuilder.AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"Git branch:         {scan.Git.Branch} ({scan.Git.PendingChangeCount} uncommitted, {scan.Git.RecentCommits.Count} recent commits)");
            resumeBuilder.AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"Doc health:         {scan.DocumentationHealth.Score}% ({scan.DocumentationHealth.Confidence} understanding)");
            if (scan.Modules.Count > 0)
            {
                resumeBuilder.AppendLine();
                resumeBuilder.AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"ARCHITECTURE MODULES ({scan.Modules.Count})");
                foreach (var mod in scan.Modules.Take(8))
                {
                    var syms = mod.KeySymbols.Length > 0 ? $" — {string.Join(", ", mod.KeySymbols.Take(5))}" : string.Empty;
                    resumeBuilder.AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"• {mod.Name} ({mod.RootPath}, {mod.FileCount} files){syms}");
                }
            }
            if (scan.UiScreens.Count > 0)
            {
                resumeBuilder.AppendLine();
                resumeBuilder.AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"UI SCREENS / PAGES ({scan.UiScreens.Count})");
                resumeBuilder.AppendLine(string.Join("   ·   ", scan.UiScreens.Take(16)));
            }
            if (scan.SchemaModels.Count > 0 || scan.DataEntities.Count > 0 || scan.ApiEndpoints.Count > 0)
            {
                resumeBuilder.AppendLine();
                resumeBuilder.AppendLine("DATABASE SCHEMA & API ENDPOINTS");
                if (scan.SchemaModels.Count > 0)
                {
                    foreach (var m in scan.SchemaModels.Take(12))
                    {
                        var fieldText = m.Fields.Length > 0 ? $"  ({string.Join(", ", m.Fields.Take(6))})" : string.Empty;
                        resumeBuilder.AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"• {m.Name}{fieldText}  [{m.Source}]");
                    }
                }
                else if (scan.DataEntities.Count > 0)
                {
                    resumeBuilder.AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"Entities ({scan.DataEntities.Count}): {string.Join(", ", scan.DataEntities.Take(18))}");
                }
                if (scan.ApiEndpoints.Count > 0)
                    resumeBuilder.AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"API Routes ({scan.ApiEndpoints.Count}): {string.Join(", ", scan.ApiEndpoints.Take(14))}");
            }
            if (scan.CodeGaps.Count > 0)
            {
                resumeBuilder.AppendLine();
                resumeBuilder.AppendLine("DETECTED CODE & QUALITY GAPS");
                foreach (var gap in scan.CodeGaps)
                    resumeBuilder.AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"⚠ {gap}");
            }
            if (scan.RunScripts.Count > 0)
            {
                resumeBuilder.AppendLine();
                resumeBuilder.AppendLine("PROJECT SCRIPTS & COMMANDS");
                foreach (var script in scan.RunScripts.Take(8))
                    resumeBuilder.AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"• {script}");
            }
            else if (!string.IsNullOrWhiteSpace(scan.SetupHint))
            {
                resumeBuilder.AppendLine();
                resumeBuilder.AppendLine("LOCAL SETUP COMMANDS");
                resumeBuilder.AppendLine(scan.SetupHint);
            }
            if (!string.IsNullOrWhiteSpace(scan.Git.DiffSummary))
            {
                resumeBuilder.AppendLine();
                resumeBuilder.AppendLine("ACTIVE UNCOMMITTED GIT DIFF (WHERE YOU STOPPED)");
                resumeBuilder.AppendLine(scan.Git.DiffSummary);
            }
        }
        resumeBuilder.AppendLine();
        resumeBuilder.AppendLine("RECENT NOTES AND CONVERSATIONS");
        resumeBuilder.AppendLine(string.Join("\r\n\r\n", lastNotes.DefaultIfEmpty("Add a note or save a conversation to record your progress.")));
        resumeBuilder.AppendLine();
        resumeBuilder.AppendLine("RECENT ACTIVITY");
        resumeBuilder.AppendLine(string.Join("\r\n", dashboard.RecentActivity.Take(6).Select(a => $"{UiTheme.FormatTimestamp(a.OccurredAtUtc)}   ·   {a.Summary}")));
        AddDetails("Resume", resumeBuilder.ToString().TrimEnd());
        AddDetails("Project Details", ProjectSetupWizard.Describe(setup.Value));
        var handoffPanel = new Panel { Dock = DockStyle.Fill };
        var handoffText = UiTheme.MemoInput(text: handoff, readOnly: false, monospace: false);
        handoffText.Dock = DockStyle.Fill;
        handoffText.AccessibleName = "Review session handoff";
        var copy = UiTheme.Button("Copy handoff", ButtonVariant.Primary, "Copy");
        copy.Dock = DockStyle.Bottom;
        copy.Click += async (_, _) => await RunAsync(() =>
        {
            if (!string.IsNullOrWhiteSpace(handoffText.Text))
                Clipboard.SetText(SecretRiskRedactor.Redact(handoffText.Text, "Handoff").Value);
            return Task.CompletedTask;
        });
        var export = UiTheme.Button("Save handoff as Markdown", ButtonVariant.Secondary, "Save");
        export.Dock = DockStyle.Bottom;
        export.Click += async (_, _) => await RunAsync(async () =>
        {
            using var picker = new SaveFileDialog { FileName = "HANDOFF.md", Filter = "Markdown (*.md)|*.md" };
            if (picker.ShowDialog(this) == DialogResult.OK)
                await File.WriteAllTextAsync(picker.FileName, SecretRiskRedactor.Redact(handoffText.Text, "Handoff").Value);
        });
        handoffPanel.Controls.Add(handoffText);
        handoffPanel.Controls.Add(export);
        handoffPanel.Controls.Add(copy);
        details.AddTab("Handoff", handoffPanel, new Padding(16));

        if (scan is not null)
        {
            if (Directory.Exists(scan.Root))
            {
                var askRoot = new TableLayoutPanel
                {
                    Dock = DockStyle.Fill,
                    ColumnCount = 1,
                    RowCount = 3,
                    BackColor = p.Surface,
                    Margin = Padding.Empty
                };
                askRoot.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
                askRoot.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
                askRoot.RowStyles.Add(new RowStyle(SizeType.Absolute, 22));
                askRoot.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

                var askBar = new TableLayoutPanel
                {
                    Dock = DockStyle.Fill,
                    ColumnCount = 3,
                    RowCount = 1,
                    BackColor = p.Surface,
                    Margin = new Padding(0, 0, 0, 4)
                };
                askBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
                askBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
                askBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

                var questionInput = UiTheme.TextInput(
                    placeholder: "Ask about this codebase (Arabic / English / Turkish) — e.g. Where is billing logic? or What is left to build?",
                    leadingIcon: "Search");
                questionInput.Dock = DockStyle.Fill;
                questionInput.Margin = new Padding(0, 2, 8, 2);
                questionInput.AccessibleName = "Ask Project Brain question";
                askBar.Controls.Add(questionInput, 0, 0);

                var searchOnlyBtn = UiTheme.Button("Search code (FTS5)", ButtonVariant.Secondary, "Search", compact: true);
                searchOnlyBtn.Margin = new Padding(0, 2, 8, 2);
                askBar.Controls.Add(searchOnlyBtn, 1, 0);

                var askAiBtn = UiTheme.Button("Ask Ollama (RAG)", ButtonVariant.Ai, "Ollama", compact: true);
                askAiBtn.Margin = new Padding(0, 2, 0, 2);
                askBar.Controls.Add(askAiBtn, 2, 0);
                askRoot.Controls.Add(askBar, 0, 0);

                var askMetaLabel = new LabelControl
                {
                    Text = "Uses incremental SQLite FTS5 code search — retrieves only the top 6 relevant code/doc chunks (~1,500 tokens) with exact file:line citations.",
                    AutoSizeMode = LabelAutoSizeMode.None,
                    Dock = DockStyle.Fill,
                    UseMnemonic = false
                };
                askMetaLabel.Appearance.Font = UiTheme.Caption(8.3f);
                askMetaLabel.Appearance.ForeColor = p.TextMuted;
                askMetaLabel.Appearance.TextOptions.HotkeyPrefix = HKeyPrefix.None;
                askMetaLabel.Appearance.TextOptions.VAlignment = VertAlignment.Center;
                askMetaLabel.Appearance.TextOptions.Trimming = Trimming.EllipsisCharacter;
                askMetaLabel.Appearance.Options.UseFont = true;
                askMetaLabel.Appearance.Options.UseForeColor = true;
                askMetaLabel.Appearance.Options.UseTextOptions = true;
                askRoot.Controls.Add(askMetaLabel, 0, 1);

                var askOutput = UiTheme.MemoInput(
                    text: "Type a question above and click 'Search code (FTS5)' for instant exact code matches, or 'Ask Ollama (RAG)' for an AI answer grounded in your real files.\r\n\r\nExample questions:\r\n• Where are the database models and API routes defined?\r\n• What was I working on in my latest uncommitted changes?\r\n• وين كود الفواتير أو الدفع؟\r\n• What tasks or tests are missing before release?",
                    readOnly: true,
                    monospace: false);
                askOutput.Dock = DockStyle.Fill;
                askOutput.AccessibleName = "Ask Project Brain answer";
                askRoot.Controls.Add(askOutput, 0, 2);

                async Task RunAskAsync(bool useAi)
                {
                    var q = questionInput.Text.Trim();
                    if (string.IsNullOrWhiteSpace(q))
                        throw new InvalidOperationException("Enter a question or keyword to search the codebase.");
                    searchOnlyBtn.Enabled = false;
                    askAiBtn.Enabled = false;
                    askMetaLabel.Text = useAi
                        ? "Indexing changed files (SQLite FTS5), retrieving top 6 code chunks, and asking local Ollama..."
                        : "Indexing changed files and running BM25 code search (SQLite FTS5)...";
                    try
                    {
                        var preferred = ReadPreferredOllamaModel();
                        var result = await services.RepoAssistant.AskAsync(dashboard.Project.Name, scan, q, preferred, useAi);
                        if (!IsCurrent(page, id) || askOutput.IsDisposed) return;

                        var citeSummary = result.Citations.Count > 0
                            ? "\r\n\r\n── REFERENCED FILES (FTS5 CITATIONS) ──\r\n" +
                              string.Join("\r\n", result.Citations.Select(c => $"• {c.Citation}  [{c.Kind} · {c.SymbolOrHeading}]"))
                            : string.Empty;
                        var noticePrefix = string.IsNullOrWhiteSpace(result.Notice) ? string.Empty : $"[Notice] {result.Notice}\r\n\r\n";
                        askMetaLabel.Text = $"Source: {result.Provider} ({result.Model})   ·   {result.Citations.Count} cited chunks   ·   ~{result.EstimatedPromptTokens:N0} prompt tokens";
                        askOutput.Text = noticePrefix + result.Answer + citeSummary;
                        askOutput.SelectionStart = 0;
                        askOutput.SelectionLength = 0;
                    }
                    finally
                    {
                        if (!askOutput.IsDisposed)
                        {
                            searchOnlyBtn.Enabled = true;
                            askAiBtn.Enabled = true;
                        }
                    }
                }

                searchOnlyBtn.Click += async (_, _) => await RunAsync(() => RunAskAsync(useAi: false));
                askAiBtn.Click += async (_, _) => await RunAsync(() => RunAskAsync(useAi: true));
                questionInput.KeyDown += async (_, args) =>
                {
                    if (args.KeyCode != Keys.Enter) return;
                    args.SuppressKeyPress = true;
                    await RunAsync(() => RunAskAsync(useAi: false));
                };

                details.AddTab("Ask Project (FTS5 + AI)", askRoot, new Padding(12));
            }

            var warnings = string.Join("\r\n", scan.Warnings);
            var activeLines = scan.CurrentItems.Select(r => $"•  [Active] {r.Text}\r\n   {r.Source}")
                .Concat(scan.BlockedItems.Select(r => $"•  [Blocked/Risk] {r.Text}\r\n   {r.Source}"))
                .Concat(scan.Git.ModifiedFiles.Select(f => $"•  [Git Modified] {f}"))
                .Concat(scan.Git.UntrackedFiles.Select(f => $"•  [Git New] {f}"));
            AddDetails($"Active & Git ({scan.CurrentItems.Count + scan.Git.PendingChangeCount})",
                string.Join("\r\n\r\n", activeLines.DefaultIfEmpty("No active or uncommitted changes detected.")));

            var doneLines = scan.CompletedItems.Select(r => $"✓  {r.Text}\r\n   {r.Source}")
                .Concat(scan.Git.RecentCommits.Select(c => $"✓  [{c.Hash} · {c.Date}] {c.Subject}"));
            AddDetails($"Done ({scan.CompletedItems.Count + scan.Git.RecentCommits.Count})",
                string.Join("\r\n\r\n", doneLines.DefaultIfEmpty("No completed items or recent commits found yet.")));

            AddDetails("Requirements", string.Join("\r\n\r\n", scan.Requirements.Select(r => $"•  {r.Text}\r\n   {r.Source}").DefaultIfEmpty("No explicit requirements found in scanned Markdown documents.")));
            AddDetails("Next steps", string.Join("\r\n\r\n", scan.NextSteps.Select(r => $"•  {r.Text}\r\n   {r.Source}").DefaultIfEmpty("Record a task in Tasks & milestones.")));
            if (Directory.Exists(scan.Root))
            {
                var dh = scan.DocumentationHealth;
                var gapLines = dh.Gaps.Count > 0
                    ? string.Join("\r\n\r\n", dh.Gaps.Select(g => $"•  [{g.Severity}] {g.FilePath}\r\n   Issue: {g.Issue}\r\n   Action: {g.Recommendation}"))
                    : "All core documentation pillars (README, Architecture, Tasks, Decisions) look complete!";
                var archSignals = new List<string>();
                if (scan.EntryPoints.Count > 0) archSignals.Add($"Entry points: {string.Join(", ", scan.EntryPoints.Take(6))}");
                if (scan.DataEntities.Count > 0) archSignals.Add($"Data entities ({scan.DataEntities.Count}): {string.Join(", ", scan.DataEntities.Take(16))}");
                if (scan.ApiEndpoints.Count > 0) archSignals.Add($"API routes ({scan.ApiEndpoints.Count}): {string.Join(", ", scan.ApiEndpoints.Take(12))}");
                var archBlock = archSignals.Count > 0 ? "\r\n\r\nDETECTED CODE STRUCTURE\r\n" + string.Join("\r\n", archSignals) : string.Empty;
                var noticesBlock = warnings.Length > 0 ? $"\r\n\r\nSCAN NOTICES\r\n{warnings}" : string.Empty;
                AddDetails($"Doc Health ({dh.Score}%)",
                    $"Documentation Health Score: {dh.Score}% ({dh.Confidence} understanding)\r\n" +
                    (string.IsNullOrWhiteSpace(dh.SummaryWarning) ? "Status: Ready for high-accuracy AI understanding." : $"Warning: {dh.SummaryWarning}") +
                    $"\r\n\r\nDOCUMENTATION AUDIT\r\n{gapLines}{archBlock}{noticesBlock}");
            }

            var filesRoot = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 2, ColumnCount = 1, BackColor = p.Surface, Margin = Padding.Empty };
            filesRoot.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
            filesRoot.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            var filePicker = UiTheme.ComboBox("Project file");
            filePicker.Dock = DockStyle.Fill;
            filePicker.Margin = new Padding(0, 0, 0, 8);
            filePicker.Properties.Items.AddRange(scan.Paths);

            var preview = UiTheme.MemoInput(
                text: "Select a project file above to preview its contents.",
                readOnly: true,
                monospace: true);
            preview.Dock = DockStyle.Fill;
            preview.AccessibleName = "Project file preview";

            filePicker.SelectedIndexChanged += async (_, _) =>
            {
                if (filePicker.SelectedItem is not string file) return;
                string content;
                try { content = await Task.Run(() => ProjectFolderScanner.ReadPreview(scan, file)); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException) { content = "File unavailable. Rescan the folder."; }
                if (!preview.IsDisposed && Equals(filePicker.SelectedItem, file)) preview.Text = content;
            };

            filesRoot.Controls.Add(filePicker, 0, 0);
            filesRoot.Controls.Add(preview, 0, 1);
            details.AddTab($"Files ({scan.Paths.Length})", filesRoot, new Padding(14));
        }

        root.Controls.Add(details, 0, nextRowIndex);
        Render(page, root);

        void AddDetails(string name, string text)
        {
            var box = UiTheme.MemoInput(text: text, readOnly: true, monospace: false);
            box.Dock = DockStyle.Fill;
            box.Properties.BorderStyle = BorderStyles.NoBorder;
            box.Properties.AppearanceReadOnly.BackColor = p.Surface;
            box.Properties.Appearance.BackColor = p.Surface;
            box.AccessibleName = name;
            details.AddTab(name, box, new Padding(16));
        }
    }
}
