using ProjectBrain.Application.Knowledge;
using ProjectBrain.Application.Projects;
using ProjectBrain.Domain.Knowledge;

namespace ProjectBrain.Desktop.Ui;

public sealed partial class MainForm
{
    private string knowledgeQuery = "";

    private async Task ShowKnowledgeAsync()
    {
        var page = Page("Knowledge & decisions");
        if (selectedProjectId is null) { Render(page, Empty("Select a project to manage knowledge.")); return; }
        var projectId = RequireProject();
        var tagSearch = knowledgeQuery.StartsWith("tag:", StringComparison.OrdinalIgnoreCase);
        var tag = tagSearch ? knowledgeQuery[4..].Trim() : string.Empty;
        var entries = tagSearch && tag.Length > 0
            ? await ReadPagesAsync(offset => services.Knowledge.SearchKnowledgeByTagAsync(projectId, tag, 100, offset))
            : await ReadPagesAsync(offset => services.Knowledge.SearchKnowledgeAsync(projectId, knowledgeQuery, 100, offset));
        var decisions = tagSearch
            ? []
            : await ReadPagesAsync(offset => services.Knowledge.SearchDecisionsAsync(projectId, knowledgeQuery, 100, offset));
        if (!IsCurrent(page, projectId)) return;
        var container = VerticalSections();
        var entryGrid = Grid();
        entryGrid.DataSource = entries.Select(item => new { item.Title, item.Content, item.Id }).ToList();
        var decisionGrid = Grid();
        decisionGrid.DataSource = decisions.Select(item => new { item.Title, Status = item.Status.ToString(), item.Context, item.Id }).ToList();
        container.Panel1.Controls.Add(entryGrid);
        container.Panel2.Controls.Add(decisionGrid);
        var toolbar = Toolbar();
        var search = new TextBox { Width = 190, Text = knowledgeQuery, PlaceholderText = "Search or tag:name", Margin = new Padding(0, 3, 8, 0) };
        search.KeyDown += async (_, args) =>
        {
            if (args.KeyCode != Keys.Enter) return;
            args.SuppressKeyPress = true;
            knowledgeQuery = search.Text.Trim();
            await RunAsync(ShowKnowledgeAsync);
        };
        toolbar.Controls.Add(search);
        toolbar.Controls.Add(Action("New knowledge", () => RunAsync(NewKnowledgeAsync)));
        toolbar.Controls.Add(Action("Edit knowledge", () => RunAsync(EditKnowledgeAsync)));
        toolbar.Controls.Add(Action("Tags", () => RunAsync(EditTagsAsync)));
        toolbar.Controls.Add(Action("New decision", () => RunAsync(NewDecisionAsync)));
        toolbar.Controls.Add(Action("Edit decision", () => RunAsync(EditDecisionAsync)));
        toolbar.Controls.Add(Action("Decision status", () => RunAsync(DecisionStatusAsync)));
        toolbar.Controls.Add(Action("Archive knowledge", () => RunAsync(ArchiveKnowledgeAsync)));
        toolbar.Controls.Add(Action("Archive decision", () => RunAsync(ArchiveDecisionAsync)));
        toolbar.Controls.Add(Action("Restore archived", () => RunAsync(RestoreKnowledgeAsync)));
        Render(page, container, toolbar);

        KnowledgeEntryRecord SelectedEntry() => entries.First(item => item.Id == SelectedId(entryGrid));
        TechnicalDecisionRecord SelectedDecision() => decisions.First(item => item.Id == SelectedId(decisionGrid));
        async Task Reload() => await ShowKnowledgeAsync();

        async Task NewKnowledgeAsync()
        {
            using var dialog = new EntryDialog("New knowledge", ("Title", "", false), ("Content", "", true));
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            await services.Knowledge.CreateKnowledgeAsync(projectId, dialog.Value("Title"), dialog.Value("Content"));
            await Reload();
        }
        async Task EditKnowledgeAsync()
        {
            var item = SelectedEntry();
            using var dialog = new EntryDialog("Edit knowledge", ("Title", item.Title, false), ("Content", item.Content, true));
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            await services.Knowledge.UpdateKnowledgeAsync(projectId, item.Id, item.Revision, dialog.Value("Title"), dialog.Value("Content"));
            await Reload();
        }
        async Task EditTagsAsync()
        {
            var item = SelectedEntry();
            var tags = await services.Knowledge.GetKnowledgeTagsAsync(projectId, item.Id);
            using var dialog = new EntryDialog("Knowledge tags", ("Comma-separated tags", string.Join(", ", tags.Select(tag => tag.Name)), false));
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
            await Reload();
        }
        async Task EditDecisionAsync()
        {
            var item = SelectedDecision();
            using var dialog = new EntryDialog("Edit decision", ("Title", item.Title, false), ("Context", item.Context, true),
                ("Rationale", item.Rationale, true), ("Alternatives", item.Alternatives, true), ("Consequences", item.Consequences, true));
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            await services.Knowledge.UpdateDecisionAsync(projectId, item.Id, item.Revision, dialog.Value("Title"),
                dialog.Value("Context"), dialog.Value("Rationale"), dialog.Value("Alternatives"), dialog.Value("Consequences"));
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
        var container = VerticalSections();
        var evidenceGrid = Grid();
        evidenceGrid.DataSource = evidence.Select(item => new
        {
            Kind = item.Kind.ToString(),
            item.Label,
            Url = item.Url.ToString(),
            Task = item.TaskId?.ToString() ?? "",
            item.Id
        }).ToList();
        var timelineGrid = Grid();
        timelineGrid.DataSource = activity.Select(item => new
        {
            When = item.OccurredAtUtc.LocalDateTime,
            item.Summary,
            Entity = item.EntityType.ToString(),
            Action = item.Kind.ToString()
        }).ToList();
        container.Panel1.Controls.Add(evidenceGrid);
        container.Panel2.Controls.Add(timelineGrid);
        var toolbar = Toolbar();
        toolbar.Controls.Add(Action("Add evidence", () => RunAsync(AddEvidenceAsync)));
        toolbar.Controls.Add(Action("Open selected link", () => RunAsync(OpenEvidenceAsync)));
        toolbar.Controls.Add(Action("Archive evidence", () => RunAsync(ArchiveEvidenceAsync)));
        toolbar.Controls.Add(Action("Restore evidence", () => RunAsync(RestoreEvidenceAsync)));
        toolbar.Controls.Add(Action("Refresh", () => RunAsync(ShowEvidenceAsync)));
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
            var item = evidence.First(row => row.Id == SelectedId(evidenceGrid));
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(item.Url.ToString()) { UseShellExecute = true });
            return Task.CompletedTask;
        }
        async Task ArchiveEvidenceAsync()
        {
            var item = evidence.First(row => row.Id == SelectedId(evidenceGrid));
            if (!Confirm($"Archive evidence '{item.Label}'?")) return;
            await services.Archive.ArchiveAsync(projectId, ProjectContentType.Evidence, item.Id);
            await ShowEvidenceAsync();
        }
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
