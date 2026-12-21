using System.Drawing;
using System.Globalization;
using DevExpress.Utils;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using ProjectBrain.Application.Knowledge;
using ProjectBrain.Application.Projects;
using ProjectBrain.Desktop.Ui.Controls;
using ProjectBrain.Desktop.Ui.Theming;
using ProjectBrain.Domain.Knowledge;

namespace ProjectBrain.Desktop.Ui;

public sealed partial class MainForm
{
    private Guid? newMemoryProject;
    private int librarySection;
    private Guid? memoryProject;
    private bool unresolvedOnly;
    private string knowledgeQuery = "";

    private async Task ShowKnowledgeAsync()
    {
        var page = Page("Knowledge & decisions");
        if (selectedProjectId is null) { Render(page, Empty("Select a project to manage knowledge.")); return; }
        var projectId = RequireProject();
        if (memoryProject != projectId)
        {
            memoryProject = projectId;
            knowledgeQuery = "";
            librarySection = 0;
            unresolvedOnly = false;
        }
        var tagSearch = knowledgeQuery.StartsWith("tag:", StringComparison.OrdinalIgnoreCase);
        var tag = tagSearch ? knowledgeQuery[4..].Trim() : string.Empty;
        var entries = tagSearch && tag.Length > 0
            ? await ReadPagesAsync(offset => services.Knowledge.SearchKnowledgeByTagAsync(projectId, tag, 100, offset))
            : await ReadPagesAsync(offset => services.Knowledge.SearchKnowledgeAsync(projectId, knowledgeQuery, 100, offset));
        var decisions = tagSearch
            ? []
            : await ReadPagesAsync(offset => services.Knowledge.SearchDecisionsAsync(projectId, knowledgeQuery, 100, offset));
        var memories = await services.Knowledge.MemoriesAsync(projectId);
        var tasks = await ReadPagesAsync(offset => services.Planning.ListTasksAsync(projectId, 100, offset));
        var milestones = await ReadPagesAsync(offset => services.Planning.ListMilestonesAsync(projectId, 100, offset));
        var scan = await GetFolderAnalysisAsync(projectId);
        if (!IsCurrent(page, projectId)) return;

        var p = UiTheme.Current;
        var container = UiTheme.SplitContainer(horizontalLayout: true, splitterPosition: 460);
        container.SizeChanged += (_, _) =>
        {
            var available = container.ClientSize.Width - Math.Max(6, container.SplitterBounds.Width);
            if (available >= 440)
                container.SplitterPosition = Math.Clamp((int)(available * 0.45), 240, available - 240);
        };

        var filter = new MemoryFilter(tagSearch ? "" : knowledgeQuery, Tag: tag, UnresolvedOnly: unresolvedOnly);
        var notes = memories.Where(filter.Matches).ToArray();
        var taskNames = tasks.ToDictionary(t => t.Id, t => t.Title);
        var milestoneNames = milestones.ToDictionary(m => m.Id, m => m.Title);
        static string LinkName(Dictionary<Guid, string> names, Guid? id) =>
            id.HasValue ? names.GetValueOrDefault(id.Value, "Archived") : "";
        var chats = entries.Where(item => item.Title.StartsWith("Conversation / ", StringComparison.Ordinal)).ToArray();
        var noteGrid = Grid();
        noteGrid.AccessibleName = "Memory Center";
        noteGrid.BindingContext = new BindingContext();
        noteGrid.DataSource = notes.Select(m => new
        {
            m.Id,
            m.Value.Title,
            m.Value.Metadata.Pinned,
            m.Value.Metadata.Category,
            m.Value.Metadata.Importance,
            m.Value.Metadata.Tags,
            Task = LinkName(taskNames, m.Value.Metadata.TaskId),
            Milestone = LinkName(milestoneNames, m.Value.Metadata.MilestoneId),
            m.Unresolved,
            Created = m.CreatedAtUtc.LocalDateTime,
            Modified = m.UpdatedAtUtc.LocalDateTime
        }).ToList();
        noteGrid.ForceInitialize();
        var memoryView = (GridView)noteGrid.MainView;
        memoryView.PopulateColumns();
        memoryView.Columns["Id"].Visible = false;
        memoryView.OptionsView.ShowAutoFilterRow = true;
        memoryView.OptionsView.ColumnAutoWidth = false;
        memoryView.Columns["Title"].Width = 220;
        memoryView.Columns["Task"].Width = 160;
        memoryView.Columns["Importance"].Width = 105;
        memoryView.Columns["Category"].Width = 150;
        var chatGrid = EntryGrid(chats, "Conversations");

        static GridControl EntryGrid(KnowledgeEntryRecord[] records, string accessibleName)
        {
            var grid = Grid();
            grid.AccessibleName = accessibleName;
            grid.BindingContext = new BindingContext();
            grid.DataSource = records.Select(item => new
            {
                item.Title,
                Updated = UiTheme.FormatTimestamp(item.UpdatedAtUtc),
                item.Id
            }).ToList();
            grid.ForceInitialize();
            var view = (GridView)grid.MainView;
            view.PopulateColumns();
            if (view.Columns["Id"] is { } idCol) idCol.Visible = false;
            if (view.Columns["Updated"] is { } updatedCol) updatedCol.Width = 120;
            return grid;
        }

        var decisionGrid = Grid();
        decisionGrid.AccessibleName = "Decisions";
        decisionGrid.BindingContext = new BindingContext();
        decisionGrid.DataSource = decisions.Select(item => new
        {
            item.Title,
            Status = item.Status.ToString(),
            item.Context,
            item.Id
        }).ToList();
        decisionGrid.ForceInitialize();
        var decisionView = (GridView)decisionGrid.MainView;
        decisionView.PopulateColumns();
        if (decisionView.Columns["Context"] is { } contextColumn) contextColumn.Visible = false;
        if (decisionView.Columns["Id"] is { } decisionIdColumn) decisionIdColumn.Visible = false;
        if (decisionView.Columns["Status"] is { } statusCol) statusCol.Width = 110;

        var subTabs = UiTheme.SubTabs();
        subTabs.Dock = DockStyle.Fill;
        var knowledgeTab = subTabs.AddTab($"All memory ({notes.Length})", noteGrid, new Padding(0));
        var conversationTab = subTabs.AddTab($"Conversations ({chats.Length})", chatGrid, new Padding(0));
        var decisionTab = subTabs.AddTab($"Decisions ({decisions.Count})", decisionGrid, new Padding(0));
        var library = subTabs.InnerTabs;
        subTabs.SelectTab(librarySection);

        GridControl ActiveEntryGrid() => library.SelectedTabPage == conversationTab ? chatGrid : noteGrid;
        container.Panel1.Controls.Add(subTabs);

        // Right detail reader card using DevExpress MemoEdit
        var detail = UiTheme.MemoInput(readOnly: true, monospace: false);
        detail.Dock = DockStyle.Fill;
        detail.Properties.BorderStyle = BorderStyles.NoBorder;
        detail.Properties.AppearanceReadOnly.BackColor = p.Surface;
        detail.Properties.Appearance.BackColor = p.Surface;
        detail.AccessibleName = "Selected library entry details";

        var detailPanel = UiTheme.Card(new Padding(1));
        detailPanel.Dock = DockStyle.Fill;

        var detailHeader = CreateFlatPanel(p.GridHeaderBack, new Padding(16, 0, 16, 0));
        detailHeader.Dock = DockStyle.Top;
        detailHeader.Height = 44;
        detailHeader.Paint += (_, e) => { using var pen = new Pen(p.Border, 1f); e.Graphics.DrawLine(pen, 0, detailHeader.Height - 1, detailHeader.Width, detailHeader.Height - 1); };
        var detailTitle = new LabelControl { Text = "ENTRY DETAILS", Dock = DockStyle.Fill, AutoSizeMode = LabelAutoSizeMode.None };
        detailTitle.Appearance.Font = UiTheme.Body(8.5f, FontStyle.Bold);
        detailTitle.Appearance.ForeColor = p.TextSecondary;
        detailTitle.Appearance.TextOptions.VAlignment = VertAlignment.Center;
        detailTitle.Appearance.Options.UseFont = true;
        detailTitle.Appearance.Options.UseForeColor = true;
        detailTitle.Appearance.Options.UseTextOptions = true;
        detailHeader.Controls.Add(detailTitle);

        var detailBody = CreateFlatPanel(p.Surface, new Padding(20, 16, 20, 16));
        detailBody.Dock = DockStyle.Fill;
        detailBody.Controls.Add(detail);
        detailPanel.Controls.Add(detailBody);
        detailPanel.Controls.Add(detailHeader);
        container.Panel2.Controls.Add(detailPanel);

        string BuildLiveFolderMemoryFallback(bool forDecisions)
        {
            if (scan is null || !Directory.Exists(scan.Root))
                return forDecisions
                    ? "Select a decision on the left to inspect its full rationale and trade-offs."
                    : "Select a note or conversation on the left to inspect it.";

            var sb = new System.Text.StringBuilder();
            sb.AppendLine("LIVE REPOSITORY INTELLIGENCE (click 'Quick Sync from Folder' to save to SQLite)");
            sb.AppendLine();
            if (forDecisions)
            {
                if (scan.Decisions.Count > 0)
                {
                    sb.AppendLine("DETECTED DECISIONS FROM DOCS:");
                    foreach (var d in scan.Decisions.Take(10))
                        sb.AppendLine(CultureInfo.InvariantCulture, $"• {d.Text} ({d.Source})");
                }
                else if (scan.TechStack.Count > 0)
                {
                    sb.AppendLine(CultureInfo.InvariantCulture, $"ADOPTED TECH STACK: {string.Join(", ", scan.TechStack)}");
                }
            }
            else
            {
                if (!string.IsNullOrWhiteSpace(scan.DetectedPurpose))
                    sb.AppendLine(CultureInfo.InvariantCulture, $"PURPOSE: {scan.DetectedPurpose}\n");
                if (scan.TechStack.Count > 0)
                    sb.AppendLine(CultureInfo.InvariantCulture, $"TECH STACK: {string.Join(", ", scan.TechStack)}");
                if (scan.Modules.Count > 0)
                {
                    sb.AppendLine("\nARCHITECTURE MODULES:");
                    foreach (var m in scan.Modules.Take(8))
                        sb.AppendLine(CultureInfo.InvariantCulture, $"• {m.Name} ({m.RootPath}, {m.FileCount} files)");
                }
                if (scan.DataEntities.Count > 0)
                    sb.AppendLine(CultureInfo.InvariantCulture, $"\nDATA ENTITIES ({scan.DataEntities.Count}): {string.Join(", ", scan.DataEntities.Take(18))}");
                if (scan.ApiEndpoints.Count > 0)
                    sb.AppendLine(CultureInfo.InvariantCulture, $"\nAPI ENDPOINTS ({scan.ApiEndpoints.Count}): {string.Join(", ", scan.ApiEndpoints.Take(14))}");
                if (!string.IsNullOrWhiteSpace(scan.SetupHint))
                    sb.AppendLine(CultureInfo.InvariantCulture, $"\nSETUP COMMANDS:\n{scan.SetupHint}");
                if (scan.DocumentationHealth.NeedsAttention)
                    sb.AppendLine(CultureInfo.InvariantCulture, $"\nDOCUMENTATION WARNING ({scan.DocumentationHealth.Score}%):\n{scan.DocumentationHealth.SummaryWarning}");
            }
            return sb.ToString().TrimEnd();
        }

        async Task UpdateDetailAsync()
        {
            if (!IsCurrent(page, projectId) || detail.IsDisposed) return;
            if (library.SelectedTabPage == decisionTab)
            {
                var selectedId = TrySelectedId(decisionGrid);
                var selected = decisions.FirstOrDefault(item => item.Id == selectedId);
                detail.Text = selected is null ? BuildLiveFolderMemoryFallback(forDecisions: true) :
                    $"{selected.Title}\r\n\r\nStatus: {selected.Status}\r\n\r\nCONTEXT\r\n{selected.Context}\r\n\r\n" +
                    $"RATIONALE\r\n{selected.Rationale}\r\n\r\nALTERNATIVES\r\n{selected.Alternatives}\r\n\r\nCONSEQUENCES\r\n{selected.Consequences}";
                return;
            }
            if (library.SelectedTabPage == knowledgeTab)
            {
                var memory = notes.FirstOrDefault(m => m.Id == TrySelectedId(noteGrid));
                if (memory == null)
                {
                    detail.Text = notes.Length == 0 && knowledgeQuery.Length == 0 && !unresolvedOnly
                        ? BuildLiveFolderMemoryFallback(false) : "No matching memory.";
                    return;
                }
                var value = memory.Value;
                var meta = value.Metadata;
                var solution = memories.FirstOrDefault(m => m.Id == meta.SolutionId);
                detail.Text = string.Join(Environment.NewLine, new[]
                {
                    value.Title, $"{meta.Category} · {meta.Importance}{(meta.Pinned ? " · Pinned" : "")}",
                    $"Created {UiTheme.FormatTimestamp(memory.CreatedAtUtc)} · Updated {UiTheme.FormatTimestamp(memory.UpdatedAtUtc)}",
                    $"Tags: {meta.Tags}", $"Task: {LinkName(taskNames, meta.TaskId)}",
                    $"Milestone: {LinkName(milestoneNames, meta.MilestoneId)}", "", value.Content,
                    meta.Category == MemoryCategory.Problem ? $"Problem: {(memory.Unresolved ? "Open" : "Resolved")}" : null,
                    meta.SolutionId.HasValue ? $"Solution: {solution?.Value.Title ?? "Archived"}\r\n{solution?.Value.Content}" : null,
                    memory.DecisionStatus.HasValue ? $"Decision: {memory.DecisionStatus}\r\nRationale: {value.Rationale}\r\nAlternatives: {value.Alternatives}\r\nConsequences: {value.Consequences}" : null
                }.Where(line => line != null));
                return;
            }
            var entryId = TrySelectedId(ActiveEntryGrid());
            var entry = entries.FirstOrDefault(item => item.Id == entryId);
            if (entry is null) { detail.Text = BuildLiveFolderMemoryFallback(forDecisions: false); return; }
            var tags = await services.Knowledge.GetKnowledgeTagsAsync(projectId, entry.Id);
            if (!IsCurrent(page, projectId) || detail.IsDisposed || library.SelectedTabPage != conversationTab || TrySelectedId(ActiveEntryGrid()) != entry.Id) return;
            detail.Text = $"{entry.Title}\r\n\r\nTags: {(tags.Count == 0 ? "None" : string.Join(", ", tags.Select(t => t.Name)))}\r\n\r\n" + entry.Content;
        }

        ((GridView)chatGrid.MainView).FocusedRowChanged += async (_, _) => await RunAsync(UpdateDetailAsync);
        ((GridView)noteGrid.MainView).FocusedRowChanged += async (_, _) => await RunAsync(UpdateDetailAsync);
        decisionView.FocusedRowChanged += async (_, _) => await RunAsync(UpdateDetailAsync);

        var toolbar = Toolbar();
        var search = UiTheme.TextInput(knowledgeQuery, "Search memory or tag:name...", leadingIcon: "Search");
        search.Width = 250;
        search.AccessibleName = "Search knowledge and decisions";
        search.KeyDown += async (_, args) =>
        {
            if (args.KeyCode != Keys.Enter) return;
            args.SuppressKeyPress = true;
            knowledgeQuery = search.Text.Trim();
            await RunAsync(ShowKnowledgeAsync);
        };
        toolbar.Controls.Add(search);
        ProjectMemory SelectedMemory() => notes.First(m => m.Id == SelectedId(noteGrid));
        async Task SaveMemory(ProjectMemory? current)
        {
            using var editor = new MemoryDialog(current, memories, tasks, milestones);
            while (editor.ShowDialog(this) == DialogResult.OK)
            {
                try
                {
                    await services.Knowledge.SaveMemoryAsync(projectId, editor.Draft, current);
                    knowledgeQuery = "";
                    unresolvedOnly = false;
                    librarySection = 0;
                    await Reload();
                    return;
                }
                catch (ArgumentException ex)
                {
                    XtraMessageBox.Show(this, ex.Message, "Review memory", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            }
        }
        toolbar.Controls.Add(Action("Quick Add Memory", () => RunAsync(() => SaveMemory(null)), ButtonVariant.Primary, "Add"));
        toolbar.Controls.Add(Action("Edit memory", () => RunAsync(() => SaveMemory(SelectedMemory())), ButtonVariant.Secondary, "Edit"));
        toolbar.Controls.Add(Action("Archive memory", () => RunAsync(async () =>
        {
            var current = SelectedMemory();
            if (!Confirm($"Archive '{current.Value.Title}'?")) return;
            await services.Archive.ArchiveAsync(projectId, current.DecisionStatus.HasValue ?
                ProjectContentType.Decision : ProjectContentType.Knowledge, current.Id);
            await Reload();
        }), ButtonVariant.Secondary, "Archive"));
        toolbar.Controls.Add(Action(unresolvedOnly ? "All problems and memories" : "Unresolved problems", () => RunAsync(async () =>
        {
            unresolvedOnly = !unresolvedOnly;
            await Reload();
        }), ButtonVariant.Secondary, "Filter"));

        toolbar.Controls.Add(Action("Add note", () => RunAsync(NewKnowledgeAsync), ButtonVariant.Primary, "Add"));
        toolbar.Controls.Add(Action("Save conversation", () => RunAsync(() => CaptureMemoryAsync(projectId, true)), ButtonVariant.Primary, "Conversation"));
        toolbar.Controls.Add(Action("Edit knowledge", () => RunAsync(EditKnowledgeAsync), ButtonVariant.Secondary, "Edit"));
        toolbar.Controls.Add(Action("Tags", () => RunAsync(EditTagsAsync), ButtonVariant.Secondary, "Tag"));
        toolbar.Controls.Add(Action("New decision", () => RunAsync(NewDecisionAsync), ButtonVariant.Primary, "Add"));
        toolbar.Controls.Add(Action("Edit decision", () => RunAsync(EditDecisionAsync), ButtonVariant.Secondary, "Edit"));
        toolbar.Controls.Add(Action("Decision status", () => RunAsync(DecisionStatusAsync), ButtonVariant.Secondary, "Check"));
        toolbar.Controls.Add(Action("Archive knowledge", () => RunAsync(ArchiveKnowledgeAsync), ButtonVariant.Secondary, "Archive"));
        toolbar.Controls.Add(Action("Archive decision", () => RunAsync(ArchiveDecisionAsync), ButtonVariant.Secondary, "Archive"));
        toolbar.Controls.Add(Action("Restore archived", () => RunAsync(RestoreKnowledgeAsync), ButtonVariant.Secondary, "Restore"));
        if (scan is not null && Directory.Exists(scan.Root))
            toolbar.Controls.Add(Action("Quick Sync from Folder", () => RunAsync(() => QuickSyncFromFolderAsync(projectId, scan, page)), ButtonVariant.Success, "Check"));

        void SetLibraryActions()
        {
            librarySection = library.SelectedTabPageIndex;
            var decision = library.SelectedTabPage == decisionTab;
            foreach (var button in toolbar.Controls.OfType<SimpleButton>())
                button.Visible = button.Text switch
                {
                    "New decision" or "Edit decision" or "Decision status" or "Archive decision" => decision,
                    "Save conversation" => library.SelectedTabPage == conversationTab,
                    "Add note" => library.SelectedTabPage == knowledgeTab,
                    "Edit knowledge" or "Archive knowledge" or "Tags" => library.SelectedTabPage == conversationTab,
                    "Edit memory" or "Archive memory" or "Unresolved problems" or "All problems and memories" => library.SelectedTabPage == knowledgeTab,
                    _ => true
                };
        }
        library.SelectedPageChanged += async (_, _) => { SetLibraryActions(); await RunAsync(UpdateDetailAsync); };
        SetLibraryActions();
        Render(page, container, toolbar);
        if (newMemoryProject == projectId && IsCurrent(page, projectId))
        {
            newMemoryProject = null;
            await SaveMemory(null);
        }
        await UpdateDetailAsync();

        KnowledgeEntryRecord SelectedEntry() => entries.First(item => item.Id == SelectedId(ActiveEntryGrid()));
        TechnicalDecisionRecord SelectedDecision() => decisions.First(item => item.Id == SelectedId(decisionGrid));
        async Task Reload() => await ShowKnowledgeAsync();

        async Task NewKnowledgeAsync()
        {
            using var dialog = new EntryDialog("Add note", ("Title", "", false), ("Content", "", true));
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            await services.Knowledge.CreateKnowledgeAsync(projectId, dialog.Value("Title"), dialog.Value("Content"));
            knowledgeQuery = "";
            await Reload();
        }
        async Task EditKnowledgeAsync()
        {
            var item = SelectedEntry();
            var title = item.Title;
            var content = item.Content;
            while (true)
            {
                using var dialog = new EntryDialog("Edit knowledge", ("Title", title, false), ("Content", content, true));
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                title = dialog.Value("Title");
                content = dialog.Value("Content");
                try
                {
                    await services.Knowledge.UpdateKnowledgeAsync(projectId, item.Id, item.Revision, title, content);
                    break;
                }
                catch (KnowledgeEntryConcurrencyException)
                {
                    item = await services.Knowledge.GetKnowledgeAsync(projectId, item.Id);
                    XtraMessageBox.Show(this, $"This knowledge entry changed elsewhere. Your edits are preserved. Current title: {item.Title}. Review before saving again.",
                        "Review knowledge changes", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            }
            await Reload();
        }
        async Task EditTagsAsync()
        {
            var item = SelectedEntry();
            var tags = await services.Knowledge.GetKnowledgeTagsAsync(projectId, item.Id);
            using var dialog = new EntryDialog("Knowledge tags", ("Comma-separated tags", string.Join(", ", tags.Select(t => t.Name)), false));
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            var values = dialog.Value("Comma-separated tags").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            await services.Knowledge.ReplaceKnowledgeTagsAsync(projectId, item.Id, values);
            await Reload();
        }
        async Task NewDecisionAsync()
        {
            using var dialog = new EntryDialog("New decision", ("Title", "", false), ("Context", "", true),
                ("Rationale", "", true), ("Alternatives", "", true), ("Consequences", "", true));
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            await services.Knowledge.CreateDecisionAsync(projectId, dialog.Value("Title"), dialog.Value("Context"),
                dialog.Value("Rationale"), dialog.Value("Alternatives"), dialog.Value("Consequences"));
            knowledgeQuery = "";
            await Reload();
        }
        async Task EditDecisionAsync()
        {
            var item = SelectedDecision();
            var title = item.Title;
            var context = item.Context;
            var rationale = item.Rationale;
            var alternatives = item.Alternatives;
            var consequences = item.Consequences;
            while (true)
            {
                using var dialog = new EntryDialog("Edit decision", ("Title", title, false), ("Context", context, true),
                    ("Rationale", rationale, true), ("Alternatives", alternatives, true), ("Consequences", consequences, true));
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                title = dialog.Value("Title");
                context = dialog.Value("Context");
                rationale = dialog.Value("Rationale");
                alternatives = dialog.Value("Alternatives");
                consequences = dialog.Value("Consequences");
                try
                {
                    await services.Knowledge.UpdateDecisionAsync(projectId, item.Id, item.Revision, title, context, rationale, alternatives, consequences);
                    break;
                }
                catch (TechnicalDecisionConcurrencyException)
                {
                    item = await services.Knowledge.GetDecisionAsync(projectId, item.Id);
                    XtraMessageBox.Show(this, $"This decision changed elsewhere. Your edits are preserved. Current title: {item.Title}; status: {item.Status}. Review before saving again.",
                        "Review decision changes", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            }
            await Reload();
        }
        async Task DecisionStatusAsync()
        {
            var item = SelectedDecision();
            var choice = Choice("Decision status", Enum.GetNames<DecisionStatus>());
            if (choice is null) return;
            await services.Knowledge.ChangeDecisionStatusAsync(projectId, item.Id, item.Revision, Enum.Parse<DecisionStatus>(choice));
            await Reload();
        }
        async Task ArchiveKnowledgeAsync()
        {
            var item = SelectedEntry();
            if (!Confirm($"Archive knowledge entry '{item.Title}'?")) return;
            await services.Archive.ArchiveAsync(projectId, ProjectContentType.Knowledge, item.Id);
            await Reload();
        }
        async Task ArchiveDecisionAsync()
        {
            var item = SelectedDecision();
            if (!Confirm($"Archive decision '{item.Title}'?")) return;
            await services.Archive.ArchiveAsync(projectId, ProjectContentType.Decision, item.Id);
            await Reload();
        }
        async Task RestoreKnowledgeAsync()
        {
            var archived = (await services.Archive.ListArchivedAsync(projectId))
                .Where(item => item.Type is ProjectContentType.Knowledge or ProjectContentType.Decision).ToArray();
            if (archived.Length == 0) throw new InvalidOperationException("No archived knowledge or decisions.");
            var choice = Choice("Restore archived content", archived.Select(item => $"{item.Type}: {item.Label} [{item.Id}]").ToArray());
            if (choice is null || !Confirm($"Restore {choice}?")) return;
            var id = Guid.Parse(choice[(choice.LastIndexOf('[') + 1)..^1]);
            var item = archived.First(row => row.Id == id);
            await services.Archive.RestoreAsync(projectId, item.Type, id);
            await Reload();
        }
    }

    private async Task ShowEvidenceAsync()
    {
        var page = Page("Evidence & timeline");
        if (selectedProjectId is null) { Render(page, Empty("Select a project to view evidence and activity.")); return; }
        var projectId = RequireProject();
        var evidence = await ReadPagesAsync(offset => services.Knowledge.ListEvidenceAsync(projectId, 100, offset));
        var activity = await ReadPagesAsync(offset => services.Activity.ListAsync(projectId, limit: 100, offset: offset));
        if (!IsCurrent(page, projectId)) return;

        var p = UiTheme.Current;
        var container = UiTheme.SplitContainer(horizontalLayout: true, splitterPosition: 460);
        container.SizeChanged += (_, _) =>
        {
            var available = container.ClientSize.Width - Math.Max(6, container.SplitterBounds.Width);
            if (available >= 440)
                container.SplitterPosition = Math.Clamp((int)(available * 0.48), 240, available - 240);
        };

        Guid? selectedEvidenceId = evidence.Count > 0 ? evidence[0].Id : null;
        DevExpressSelectableRowCard? selectedEvidenceCard = null;

        var references = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoScroll = true,
            BackColor = p.Surface,
            Padding = new Padding(14, 10, 14, 14)
        };
        NativeWindowChrome.ApplyDarkScrollbars(references, p.Mode);
        if (evidence.Count == 0)
        {
            var emptyEv = new LabelControl
            {
                Text = "No evidence references yet. Add a pull request, commit, or documentation link to a task or project.",
                Width = 380,
                Height = 72,
                AutoSizeMode = LabelAutoSizeMode.Vertical
            };
            emptyEv.Appearance.ForeColor = p.TextMuted;
            emptyEv.Appearance.Font = UiTheme.Body(9.5f);
            emptyEv.Appearance.Options.UseForeColor = true;
            emptyEv.Appearance.Options.UseFont = true;
            references.Controls.Add(emptyEv);
        }
        foreach (var item in evidence)
        {
            var card = new DevExpressSelectableRowCard(item.Label, item.Url.ToString(), item.Kind.ToString(), "Evidence", p.Accent, p.AccentSoft);
            card.AccessibleName = $"Select evidence {item.Label}";
            if (selectedEvidenceId == item.Id)
            {
                card.Selected = true;
                selectedEvidenceCard = card;
            }
            card.Click += (_, _) =>
            {
                if (selectedEvidenceCard is not null) selectedEvidenceCard.Selected = false;
                selectedEvidenceId = item.Id;
                selectedEvidenceCard = card;
                card.Selected = true;
            };
            references.Controls.Add(card);
        }
        void FitReferenceWidths()
        {
            var width = Math.Max(180, references.ClientSize.Width - references.Padding.Horizontal - SystemInformation.VerticalScrollBarWidth - 6);
            foreach (Control card in references.Controls) card.Width = width;
        }
        references.SizeChanged += (_, _) => FitReferenceWidths();
        references.HandleCreated += (_, _) => FitReferenceWidths();

        var evidencePanel = UiTheme.Card(new Padding(1));
        evidencePanel.Dock = DockStyle.Fill;

        var evidenceHeader = CreateFlatPanel(p.GridHeaderBack, new Padding(16, 0, 16, 0));
        evidenceHeader.Dock = DockStyle.Top;
        evidenceHeader.Height = 44;
        evidenceHeader.Paint += (_, e) => { using var pen = new Pen(p.Border, 1f); e.Graphics.DrawLine(pen, 0, evidenceHeader.Height - 1, evidenceHeader.Width, evidenceHeader.Height - 1); };
        var evHeadFlow = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, BackColor = p.GridHeaderBack, Padding = new Padding(0, 10, 0, 0) };
        var evHeadLbl = new LabelControl { Text = "EVIDENCE REFERENCES", Margin = new Padding(0, 4, 8, 0) };
        evHeadLbl.Appearance.Font = UiTheme.Body(8.5f, FontStyle.Bold);
        evHeadLbl.Appearance.ForeColor = p.TextSecondary;
        evHeadLbl.Appearance.Options.UseFont = true;
        evHeadLbl.Appearance.Options.UseForeColor = true;
        evHeadFlow.Controls.Add(evHeadLbl);
        evHeadFlow.Controls.Add(UiTheme.Badge(evidence.Count.ToString(CultureInfo.InvariantCulture), p.AccentSoft, p.Accent));
        evidenceHeader.Controls.Add(evHeadFlow);

        var noticeWrap = CreateFlatPanel(p.Surface, new Padding(14, 10, 14, 2));
        noticeWrap.Dock = DockStyle.Top;
        noticeWrap.Height = 46;
        var notice = UiTheme.Card(new Padding(12, 6, 12, 6), accentStripe: p.Warning, elevated: true);
        notice.Dock = DockStyle.Fill;
        var noticeLbl = new LabelControl
        {
            Text = "References do not automatically verify tasks — review explicitly before verifying.",
            Dock = DockStyle.Fill,
            AutoSizeMode = LabelAutoSizeMode.None,
            AccessibleName = "Evidence does not automatically verify tasks"
        };
        noticeLbl.Appearance.ForeColor = p.TextSecondary;
        noticeLbl.Appearance.Font = UiTheme.Caption(8.5f);
        noticeLbl.Appearance.TextOptions.VAlignment = VertAlignment.Center;
        noticeLbl.Appearance.Options.UseForeColor = true;
        noticeLbl.Appearance.Options.UseFont = true;
        noticeLbl.Appearance.Options.UseTextOptions = true;
        notice.Controls.Add(noticeLbl);
        noticeWrap.Controls.Add(notice);

        evidencePanel.Controls.Add(references);
        evidencePanel.Controls.Add(noticeWrap);
        evidencePanel.Controls.Add(evidenceHeader);
        container.Panel1.Controls.Add(evidencePanel);

        // Right pane: Project timeline
        var timeline = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoScroll = true,
            BackColor = p.Surface,
            Padding = new Padding(14, 12, 14, 14)
        };
        NativeWindowChrome.ApplyDarkScrollbars(timeline, p.Mode);
        if (activity.Count == 0)
        {
            var emptyAct = new LabelControl
            {
                Text = "No project activity recorded yet.",
                Width = 380,
                Height = 68,
                AutoSizeMode = LabelAutoSizeMode.Vertical
            };
            emptyAct.Appearance.ForeColor = p.TextMuted;
            emptyAct.Appearance.Font = UiTheme.Body(9.5f);
            emptyAct.Appearance.Options.UseForeColor = true;
            emptyAct.Appearance.Options.UseFont = true;
            timeline.Controls.Add(emptyAct);
        }
        foreach (var item in activity)
        {
            var entityName = item.EntityType.ToString();
            var stripe = entityName.Contains("Task", StringComparison.OrdinalIgnoreCase) ? p.Accent
                : entityName.Contains("Decision", StringComparison.OrdinalIgnoreCase) ? p.AiAccent
                : p.Success;
            var row = new DevExpressCardPanel
            {
                Width = 320,
                Height = 60,
                Margin = new Padding(0, 0, 0, 8),
                Padding = new Padding(14, 8, 12, 8),
                CornerRadius = 8,
                FillColor = p.SurfaceElevated,
                BorderColor = p.Border,
                AccentStripeColor = stripe,
                AccessibleName = $"{item.Summary} at {UiTheme.FormatTimestamp(item.OccurredAtUtc)}"
            };
            var meta = new LabelControl
            {
                Text = $"{UiTheme.FormatTimestamp(item.OccurredAtUtc)}   ·   {item.EntityType}   ·   {item.Kind}",
                Dock = DockStyle.Bottom,
                Height = 18,
                AutoSizeMode = LabelAutoSizeMode.None
            };
            meta.Appearance.Font = UiTheme.Caption(8f);
            meta.Appearance.ForeColor = p.TextMuted;
            meta.Appearance.TextOptions.Trimming = Trimming.EllipsisCharacter;
            meta.Appearance.Options.UseFont = true;
            meta.Appearance.Options.UseForeColor = true;
            meta.Appearance.Options.UseTextOptions = true;

            var summary = new LabelControl
            {
                Text = item.Summary,
                Dock = DockStyle.Top,
                Height = 22,
                AutoSizeMode = LabelAutoSizeMode.None
            };
            summary.Appearance.Font = UiTheme.Body(9.5f, FontStyle.Bold);
            summary.Appearance.ForeColor = p.TextPrimary;
            summary.Appearance.TextOptions.Trimming = Trimming.EllipsisCharacter;
            summary.Appearance.Options.UseFont = true;
            summary.Appearance.Options.UseForeColor = true;
            summary.Appearance.Options.UseTextOptions = true;

            row.Controls.Add(meta);
            row.Controls.Add(summary);
            timeline.Controls.Add(row);
        }
        void FitTimelineWidths()
        {
            var width = Math.Max(180, timeline.ClientSize.Width - timeline.Padding.Horizontal - SystemInformation.VerticalScrollBarWidth - 12);
            foreach (Control row in timeline.Controls) row.Width = width;
        }
        timeline.SizeChanged += (_, _) => FitTimelineWidths();
        timeline.HandleCreated += (_, _) => FitTimelineWidths();
        timeline.Layout += (_, _) => FitTimelineWidths();

        var timelinePanel = UiTheme.Card(new Padding(1));
        timelinePanel.Dock = DockStyle.Fill;

        var tlHeader = CreateFlatPanel(p.GridHeaderBack, new Padding(16, 0, 16, 0));
        tlHeader.Dock = DockStyle.Top;
        tlHeader.Height = 44;
        tlHeader.Paint += (_, e) => { using var pen = new Pen(p.Border, 1f); e.Graphics.DrawLine(pen, 0, tlHeader.Height - 1, tlHeader.Width, tlHeader.Height - 1); };
        var tlHeadFlow = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, BackColor = p.GridHeaderBack, Padding = new Padding(0, 10, 0, 0) };
        var tlHeadLbl = new LabelControl { Text = "PROJECT TIMELINE", Margin = new Padding(0, 4, 8, 0) };
        tlHeadLbl.Appearance.Font = UiTheme.Body(8.5f, FontStyle.Bold);
        tlHeadLbl.Appearance.ForeColor = p.TextSecondary;
        tlHeadLbl.Appearance.Options.UseFont = true;
        tlHeadLbl.Appearance.Options.UseForeColor = true;
        tlHeadFlow.Controls.Add(tlHeadLbl);
        tlHeadFlow.Controls.Add(UiTheme.Badge(activity.Count.ToString(CultureInfo.InvariantCulture), p.SuccessSoft, p.Success));
        tlHeader.Controls.Add(tlHeadFlow);

        timelinePanel.Controls.Add(timeline);
        timelinePanel.Controls.Add(tlHeader);
        container.Panel2.Controls.Add(timelinePanel);

        var toolbar = Toolbar();
        toolbar.Controls.Add(Action("Add evidence", () => RunAsync(AddEvidenceAsync), ButtonVariant.Primary, "Add"));
        toolbar.Controls.Add(Action("Open selected link", () => RunAsync(OpenEvidenceAsync), ButtonVariant.Secondary, "Open"));
        toolbar.Controls.Add(Action("Archive evidence", () => RunAsync(ArchiveEvidenceAsync), ButtonVariant.Secondary, "Archive"));
        toolbar.Controls.Add(Action("Restore evidence", () => RunAsync(RestoreEvidenceAsync), ButtonVariant.Secondary, "Restore"));
        toolbar.Controls.Add(Action("Refresh", () => RunAsync(ShowEvidenceAsync), ButtonVariant.Secondary, "Refresh"));
        Render(page, container, toolbar);

        async Task AddEvidenceAsync()
        {
            using var dialog = new EntryDialog("Add evidence reference", ("Label", "", false), ("URL", "", false));
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            var kind = Choice("Evidence type", Enum.GetNames<EvidenceKind>());
            if (kind is null) return;
            var tasks = await ReadPagesAsync(offset => services.Planning.ListTasksAsync(projectId, 100, offset));
            var taskChoice = Choice("Related task", ProjectEvidence.Concat(tasks.Select(task => $"{task.Title} [{task.Id}]")).ToArray());
            if (taskChoice is null) return;
            Guid? taskId = taskChoice == "(Project)" ? null : Guid.Parse(taskChoice[(taskChoice.LastIndexOf('[') + 1)..^1]);
            await services.Knowledge.AddEvidenceAsync(projectId, Enum.Parse<EvidenceKind>(kind), dialog.Value("Label"), dialog.Value("URL"), taskId);
            await ShowEvidenceAsync();
        }
        Task OpenEvidenceAsync()
        {
            var item = SelectedEvidence();
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(item.Url.ToString()) { UseShellExecute = true });
            return Task.CompletedTask;
        }
        async Task ArchiveEvidenceAsync()
        {
            var item = SelectedEvidence();
            if (!Confirm($"Archive evidence '{item.Label}'?")) return;
            await services.Archive.ArchiveAsync(projectId, ProjectContentType.Evidence, item.Id);
            await ShowEvidenceAsync();
        }
        EvidenceReference SelectedEvidence() => selectedEvidenceId is { } id
            ? evidence.First(row => row.Id == id)
            : throw new InvalidOperationException("Select an evidence reference first.");
        async Task RestoreEvidenceAsync()
        {
            var archived = (await services.Archive.ListArchivedAsync(projectId))
                .Where(item => item.Type == ProjectContentType.Evidence).ToArray();
            if (archived.Length == 0) throw new InvalidOperationException("No archived evidence.");
            var choice = Choice("Restore evidence", archived.Select(item => $"{item.Label} [{item.Id}]").ToArray());
            if (choice is null || !Confirm($"Restore {choice}?")) return;
            var id = Guid.Parse(choice[(choice.LastIndexOf('[') + 1)..^1]);
            await services.Archive.RestoreAsync(projectId, ProjectContentType.Evidence, id);
            await ShowEvidenceAsync();
        }
    }
}
