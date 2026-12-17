using System.Drawing;
using ProjectBrain.Application.Folders;
using ProjectBrain.Application.Projects;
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
            status.Text = "Could not save the startup project preference.";
        }
    }

    private Task OpenWorkspaceFolderAsync() => ChooseWorkspaceFolderAsync(null);

    private async Task ChooseWorkspaceFolderAsync(Guid? attachTo)
    {
        if (openingFolder) return;
        using var picker = new FolderBrowserDialog { Description = "Choose the root folder of your project", UseDescriptionForTitle = true };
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
            await RefreshProjectsAsync();
            tabs.SelectedTab = Page("Workspace");
        }
        finally { openingFolder = false; }
    }

    private async Task<FolderAnalysis?> GetFolderAnalysisAsync(Guid projectId)
    {
        var folder = Bindings.GetFolder(projectId);
        if (folder is null) return null;
        if (!Directory.Exists(folder))
            return new(folder, "Unavailable", [], [], [], ["Folder unavailable. Reconnect its new location to resume scanning."]);
        return await Task.Run(() => ProjectFolderScanner.Scan(folder));
    }

    private async Task AnalyzeFolderAsync(Guid id, FolderAnalysis scan, TabPage page)
    {
        var excerpts = string.Join("\n\n", scan.DocumentExcerpts.Take(8).Select(doc =>
            $"[{doc.Source}]\n{doc.Text[..Math.Min(doc.Text.Length, 700)]}"));
        var input = $"Documented phase: {scan.Phase}\n{excerpts}";
        var reviewed = ProjectBrain.Application.Prompts.SecretRiskRedactor.Redact(input, "Folder summary");
        var answer = await services.LocalAi.AnalyzeAsync(reviewed.Value);
        if (!IsCurrent(page, id)) return;
        using var dialog = new EntryDialog("Review local AI handoff", ("Session summary", answer.Content, true));
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        await services.Knowledge.CreateKnowledgeAsync(id, "Note / AI handoff", dialog.Value("Session summary"));
        if (IsCurrent(page, id)) await RefreshCurrentPageAsync();
    }

    private async Task CaptureMemoryAsync(Guid projectId, bool conversation)
    {
        var field = conversation ? "Conversation transcript (up to 12,000 characters)" : "Where you stopped and what comes next";
        using var dialog = new EntryDialog(conversation ? "Save conversation" : "Add session note",
            ("Title", "", false), (field, "", true));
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
            MessageBox.Show(this, $"Enter a title of 1 to {160 - prefix.Length} characters and up to 12,000 characters of content.",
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
        if (selectedProjectId is not Guid id) { Render(page, Empty("Open a project folder.")); return; }
        var scan = await GetFolderAnalysisAsync(id);
        var dashboard = await services.Dashboard.GetAsync(id);
        var notes = await services.Knowledge.RecentAsync(id, 4);
        if (!IsCurrent(page, id)) return;

        var p = UiTheme.Current;
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 4, ColumnCount = 1, BackColor = p.Canvas, Margin = Padding.Empty };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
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
        repoLayout.Controls.Add(new PictureBox
        {
            Image = UiTheme.IconImage("Projects", scan is null ? p.TextMuted : p.Accent, 16),
            Dock = DockStyle.Fill,
            SizeMode = PictureBoxSizeMode.CenterImage,
            BackColor = p.SurfaceElevated,
            Margin = Padding.Empty
        }, 0, 0);
        repoLayout.Controls.Add(new Label
        {
            Text = scan is null ? "No repository folder linked yet — link a folder to scan docs and tasks." : scan.Root,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true,
            UseMnemonic = false,
            Font = scan is null ? UiTheme.Body(9f) : UiTheme.Mono(8.5f),
            ForeColor = scan is null ? p.TextSecondary : p.TextPrimary,
            BackColor = p.SurfaceElevated,
            Margin = new Padding(6, 0, 8, 0)
        }, 1, 0);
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
            repoBadges.Controls.Add(UiTheme.Badge($"{scan.Paths.Length} files", p.AccentSoft, p.Accent));
            repoBadges.Controls.Add(UiTheme.Badge($"{scan.DocumentExcerpts.Count} docs", p.InfoSoft, p.Info));
            repoBadges.Controls.Add(UiTheme.Badge($"{scan.NextSteps.Length} next steps", p.SuccessSoft, p.Success));
        }
        else
        {
            repoBadges.Controls.Add(UiTheme.Badge("Unlinked", p.WarningSoft, p.Warning, showDot: true));
        }
        repoLayout.Controls.Add(repoBadges, 2, 0);
        repoBar.Controls.Add(repoLayout);
        root.Controls.Add(repoBar, 0, 0);

        // 2. Action toolbar
        var actions = Toolbar();
        actions.Controls.Add(Action("Open folder", () => RunAsync(OpenWorkspaceFolderAsync), ButtonVariant.Secondary, "Open"));
        if (scan is null || !Directory.Exists(scan.Root))
            actions.Controls.Add(Action("Link this project", () => RunAsync(() => ChooseWorkspaceFolderAsync(id)), ButtonVariant.Primary, "Link"));
        else
            actions.Controls.Add(Action("Rescan", () => RunAsync(ShowWorkspaceAsync), ButtonVariant.Secondary, "Refresh"));
        if (scan?.DocumentExcerpts.Count > 0)
            actions.Controls.Add(Action("Analyze with Ollama", () => RunAsync(() => AnalyzeFolderAsync(id, scan, page)), ButtonVariant.Ai, "Ollama"));
        actions.Controls.Add(Action("Add note", () => RunAsync(() => CaptureMemoryAsync(id, false)), ButtonVariant.Secondary, "Add"));
        actions.Controls.Add(Action("Save conversation", () => RunAsync(() => CaptureMemoryAsync(id, true)), ButtonVariant.Secondary, "Conversation"));
        root.Controls.Add(actions, 0, 1);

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
        focusHeader.Controls.Add(new Label
        {
            Text = "Next task",
            AutoSize = true,
            Font = UiTheme.Heading(12.5f),
            ForeColor = p.TextPrimary,
            BackColor = p.Surface,
            Margin = new Padding(0, 2, 10, 0)
        });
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

        var choices = new ModernComboBox { AccessibleName = "Recommended task", DropDownWidth = 520 };
        foreach (var title in dashboard.NextActions.Select(action => action.Title)
            .Concat(scan?.NextSteps.Select(step => step.Text) ?? []).Distinct(StringComparer.OrdinalIgnoreCase))
            choices.Items.Add(title);
        if (choices.Items.Count > 0) choices.SelectedIndex = 0;
        else choices.Items.Add("Choose a task or enter an objective in Codex prompts.");
        if (choices.SelectedIndex < 0) choices.SelectedIndex = 0;

        var choicesFrame = UiTheme.ComboFrame(choices);
        choicesFrame.Dock = DockStyle.Fill;
        choicesFrame.Margin = new Padding(0, 2, 10, 2);
        actionRow.Controls.Add(choicesFrame, 0, 0);

        var draft = UiTheme.Button("Draft Codex prompt", ButtonVariant.Primary, "Prompt");
        draft.Margin = new Padding(0, 2, 8, 2);
        draft.Click += (_, _) =>
        {
            requestedPrompt = (id, choices.SelectedItem?.ToString() ?? "");
            tabs.SelectedTab = Page("Prompt generator");
        };
        actionRow.Controls.Add(draft, 1, 0);

        if (scan is not null)
        {
            var addTask = UiTheme.Button("Add to tasks", ButtonVariant.Secondary, "Add");
            addTask.Margin = new Padding(0, 2, 0, 2);
            addTask.Click += async (_, _) => await RunAsync(async () =>
            {
                var suggestion = scan.NextSteps.FirstOrDefault(step => step.Text == choices.SelectedItem?.ToString());
                if (suggestion is null) throw new InvalidOperationException("Select a suggestion from the project documents first.");
                await AddSuggestedTaskAsync(id, suggestion);
            });
            actionRow.Controls.Add(addTask, 2, 0);
        }
        focusLayout.Controls.Add(actionRow, 0, 1);

        if (scan is not null)
        {
            var hints = new Label
            {
                AutoSize = true,
                MaximumSize = new Size(920, 0),
                AutoEllipsis = true,
                Font = UiTheme.Mono(8.5f),
                ForeColor = p.TextMuted,
                BackColor = p.Surface,
                Margin = new Padding(2, 8, 0, 0)
            };
            void UpdateHints()
            {
                var task = choices.SelectedItem?.ToString() ?? "";
                var source = scan.NextSteps.FirstOrDefault(s => s.Text == task)?.Source;
                var paths = ProjectFolderScanner.SuggestedPaths(scan, task);
                var items = paths.Prepend(source).Where(path => !string.IsNullOrEmpty(path)).ToArray();
                hints.Text = items.Length == 0 ? "No matching source files suggested for this item." : "Source  ·  " + string.Join("   ·   ", items);
            }
            choices.SelectedIndexChanged += (_, _) => UpdateHints();
            UpdateHints();
            focusLayout.Controls.Add(hints, 0, 2);
        }

        focus.Controls.Add(focusLayout);
        root.Controls.Add(focus, 0, 2);

        // 4. Modern underlined sub-tabs
        var details = new ModernSubTabs { Dock = DockStyle.Fill, AccessibleName = "Workspace details" };
        var lastNotes = notes.OrderByDescending(n => n.UpdatedAtUtc).Take(4)
            .Select(n => $"{n.Title}\n{n.Content[..Math.Min(n.Content.Length, 500)]}");
        var resume = $"Tracked phase:      {dashboard.DevelopmentPhase}\nDocumented phase:   {scan?.Phase ?? "Folder not linked"}\n\n" +
            $"RECENT NOTES AND CONVERSATIONS\n{string.Join("\n\n", lastNotes.DefaultIfEmpty("Add a session note to record where you stopped."))}\n\n" +
            $"RECENT ACTIVITY\n{string.Join("\n", dashboard.RecentActivity.Take(6).Select(a => $"{UiTheme.FormatTimestamp(a.OccurredAtUtc)}   ·   {a.Summary}"))}";
        AddDetails("Resume", resume);

        if (scan is not null)
        {
            var warnings = string.Join("\n", scan.Warnings);
            AddDetails("Requirements", string.Join("\n\n", scan.Requirements.Select(r => $"•  {r.Text}\n   {r.Source}").DefaultIfEmpty("No explicit requirements found in scanned Markdown documents.")));
            AddDetails("Next steps", string.Join("\n\n", scan.NextSteps.Select(r => $"•  {r.Text}\n   {r.Source}").DefaultIfEmpty("Record a task in Tasks & milestones.")));

            var filesRoot = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 2, ColumnCount = 1, BackColor = p.Surface, Margin = Padding.Empty };
            filesRoot.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
            filesRoot.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            var filePicker = new ModernComboBox { AccessibleName = "Project file" };
            filePicker.Items.AddRange(scan.Paths);
            var filePickerFrame = UiTheme.ComboFrame(filePicker);
            filePickerFrame.Dock = DockStyle.Fill;
            filePickerFrame.Margin = new Padding(0, 0, 0, 8);

            var preview = new RichTextBox
            {
                Dock = DockStyle.Fill,
                ReadOnly = true,
                DetectUrls = false,
                BorderStyle = BorderStyle.None,
                BackColor = p.InputBack,
                ForeColor = p.TextPrimary,
                Font = UiTheme.Mono(9.5f),
                AccessibleName = "Project file preview",
                Text = "Select a project file above to preview its contents."
            };
            var previewFrame = UiTheme.RichTextFrame(preview);
            previewFrame.Dock = DockStyle.Fill;

            filePicker.SelectedIndexChanged += async (_, _) =>
            {
                if (filePicker.SelectedItem is not string file) return;
                string content;
                try { content = await Task.Run(() => ProjectFolderScanner.ReadPreview(scan, file)); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException) { content = "File unavailable. Rescan the folder."; }
                if (!preview.IsDisposed && Equals(filePicker.SelectedItem, file)) preview.Text = content;
            };

            filesRoot.Controls.Add(filePickerFrame, 0, 0);
            filesRoot.Controls.Add(previewFrame, 0, 1);
            details.AddTab($"Files ({scan.Paths.Length})", filesRoot, new Padding(14));

            if (warnings.Length > 0) AddDetails("Scan notices", warnings);
        }

        root.Controls.Add(details, 0, 3);
        Render(page, root);

        void AddDetails(string name, string text)
        {
            var box = new RichTextBox
            {
                Dock = DockStyle.Fill,
                BorderStyle = BorderStyle.None,
                BackColor = p.Surface,
                ForeColor = p.TextPrimary,
                ReadOnly = true,
                Text = text,
                DetectUrls = false,
                Font = UiTheme.Body(10f),
                AccessibleName = name
            };
            NativeWindowChrome.ApplyDarkScrollbars(box, p.Mode);
            FormatRichHeadings(box, "RECENT NOTES AND CONVERSATIONS", "RECENT ACTIVITY");
            details.AddTab(name, box, new Padding(16));
        }
    }

    private static void FormatRichHeadings(RichTextBox box, params string[] headings)
    {
        var p = UiTheme.Current;
        foreach (var heading in headings)
        {
            var index = box.Text.IndexOf(heading, StringComparison.Ordinal);
            if (index < 0) continue;
            box.Select(index, heading.Length);
            box.SelectionColor = p.Accent;
            box.SelectionFont = UiTheme.Body(8.5f, FontStyle.Bold);
        }
        box.Select(0, 0);
    }
}
