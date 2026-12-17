using System.Drawing;
using System.Globalization;
using ProjectBrain.Application.Knowledge;
using ProjectBrain.Application.Projects;
using ProjectBrain.Desktop.Ui.Controls;
using ProjectBrain.Desktop.Ui.Theming;
using ProjectBrain.Domain.Knowledge;

namespace ProjectBrain.Desktop.Ui;

public sealed partial class MainForm
{
    private int librarySection;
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

        var p = UiTheme.Current;
        var container = new SplitContainer
        {
            Dock = DockStyle.Fill,
            Orientation = Orientation.Vertical,
            SplitterWidth = 10,
            BackColor = p.Canvas
        };
        container.Panel1.BackColor = p.Canvas;
        container.Panel2.BackColor = p.Canvas;
        container.SizeChanged += (_, _) =>
        {
            var available = container.ClientSize.Width - container.SplitterWidth;
            if (available >= 440)
                container.SplitterDistance = Math.Clamp((int)(available * 0.45), 240, available - 240);
        };

        var notes = entries.Where(item => !item.Title.StartsWith("Conversation / ", StringComparison.Ordinal)).ToArray();
        var chats = entries.Where(item => item.Title.StartsWith("Conversation / ", StringComparison.Ordinal)).ToArray();
        var noteGrid = EntryGrid(notes);
        var chatGrid = EntryGrid(chats);

        static DataGridView EntryGrid(KnowledgeEntryRecord[] records)
        {
            var grid = Grid();
            grid.DataBindingComplete += (_, _) =>
            {
                if (grid.Columns["Id"] is { } column) column.Visible = false;
                if (grid.Columns["Updated"] is { } updatedCol) updatedCol.FillWeight = 36;
            };
            grid.DataSource = records.Select(item => new
            {
                item.Title,
                Updated = UiTheme.FormatTimestamp(item.UpdatedAtUtc),
                item.Id
            }).ToList();
            return grid;
        }

        var decisionGrid = Grid();
        decisionGrid.DataBindingComplete += (_, _) =>
        {
            if (decisionGrid.Columns["Context"] is { } contextColumn) contextColumn.Visible = false;
            if (decisionGrid.Columns["Id"] is { } decisionIdColumn) decisionIdColumn.Visible = false;
            if (decisionGrid.Columns["Status"] is { } statusCol) statusCol.FillWeight = 34;
        };
        decisionGrid.DataSource = decisions.Select(item => new { item.Title, Status = item.Status.ToString(), item.Context, item.Id }).ToList();

        var subTabs = new ModernSubTabs { Dock = DockStyle.Fill };
        var knowledgeTab = subTabs.AddTab($"Notes ({notes.Length})", noteGrid, new Padding(0));
        var conversationTab = subTabs.AddTab($"Conversations ({chats.Length})", chatGrid, new Padding(0));
        var decisionTab = subTabs.AddTab($"Decisions ({decisions.Count})", decisionGrid, new Padding(0));
        var library = subTabs.InnerTabs;
        subTabs.SelectTab(librarySection);

        DataGridView ActiveEntryGrid() => library.SelectedTab == conversationTab ? chatGrid : noteGrid;
        container.Panel1.Controls.Add(subTabs);

        // Right detail reader card
        var detail = new RichTextBox
        {
            Dock = DockStyle.Fill,
            ReadOnly = true,
            BorderStyle = BorderStyle.None,
            BackColor = p.Surface,
            ForeColor = p.TextPrimary,
            Font = UiTheme.Body(10f),
            AccessibleName = "Selected library entry details"
        };
        var detailPanel = UiTheme.Card(new Padding(1));
        detailPanel.Dock = DockStyle.Fill;

        var detailHeader = new Panel { Dock = DockStyle.Top, Height = 44, BackColor = p.GridHeaderBack, Padding = new Padding(16, 0, 16, 0) };
        detailHeader.Paint += (_, e) => { using var pen = new Pen(p.Border, 1f); e.Graphics.DrawLine(pen, 0, detailHeader.Height - 1, detailHeader.Width, detailHeader.Height - 1); };
        detailHeader.Controls.Add(new Label
        {
            Text = "ENTRY DETAILS",
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            Font = UiTheme.Body(8.5f, FontStyle.Bold),
            ForeColor = p.TextSecondary,
            BackColor = p.GridHeaderBack
        });

        var detailBody = new Panel { Dock = DockStyle.Fill, BackColor = p.Surface, Padding = new Padding(20, 16, 20, 16) };
        detailBody.Controls.Add(detail);
        detailPanel.Controls.Add(detailBody);
        detailPanel.Controls.Add(detailHeader);
        container.Panel2.Controls.Add(detailPanel);

        async Task UpdateDetailAsync()
        {
            if (!IsCurrent(page, projectId) || detail.IsDisposed) return;
            if (library.SelectedTab == decisionTab)
            {
                var selectedId = decisionGrid.CurrentRow?.Cells["Id"].Value as Guid?;
                var selected = decisions.FirstOrDefault(item => item.Id == selectedId);
                detail.Text = selected is null ? "Select a decision on the left to inspect its full rationale and trade-offs." :
                    $"{selected.Title}\n\nStatus: {selected.Status}\n\nCONTEXT\n{selected.Context}\n\n" +
                    $"RATIONALE\n{selected.Rationale}\n\nALTERNATIVES\n{selected.Alternatives}\n\nCONSEQUENCES\n{selected.Consequences}";
                if (selected is not null)
                    StyleEntryReader(detail, selected.Title, "CONTEXT", "RATIONALE", "ALTERNATIVES", "CONSEQUENCES");
                return;
            }
            var entryId = ActiveEntryGrid().CurrentRow?.Cells["Id"].Value as Guid?;
            var entry = entries.FirstOrDefault(item => item.Id == entryId);
            if (entry is null) { detail.Text = "Select a note or conversation on the left to inspect it."; return; }
            var tags = await services.Knowledge.GetKnowledgeTagsAsync(projectId, entry.Id);
            if (!IsCurrent(page, projectId) || detail.IsDisposed || library.SelectedTab == decisionTab || ActiveEntryGrid().CurrentRow?.Cells["Id"].Value is not Guid current || current != entry.Id) return;
            detail.Text = $"{entry.Title}\n\nTags: {(tags.Count == 0 ? "None" : string.Join(", ", tags.Select(t => t.Name)))}\n\n" + entry.Content;
            StyleEntryReader(detail, entry.Title);
        }

        chatGrid.SelectionChanged += async (_, _) => await RunAsync(UpdateDetailAsync);
        noteGrid.SelectionChanged += async (_, _) => await RunAsync(UpdateDetailAsync);
        decisionGrid.SelectionChanged += async (_, _) => await RunAsync(UpdateDetailAsync);

        var toolbar = Toolbar();
        var search = new TextBox
        {
            Width = 230,
            Text = knowledgeQuery,
            PlaceholderText = "Search notes or tag:name...",
            AccessibleName = "Search knowledge and decisions"
        };
        search.KeyDown += async (_, args) =>
        {
            if (args.KeyCode != Keys.Enter) return;
            args.SuppressKeyPress = true;
            knowledgeQuery = search.Text.Trim();
            await RunAsync(ShowKnowledgeAsync);
        };
        var searchFrame = UiTheme.InputFrame(search, "Search");
        searchFrame.Width = 250;
        toolbar.Controls.Add(searchFrame);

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

        void SetLibraryActions()
        {
            librarySection = library.SelectedIndex;
            var decision = library.SelectedTab == decisionTab;
            foreach (var button in toolbar.Controls.OfType<Button>())
                button.Visible = button.Text switch
                {
                    "New decision" or "Edit decision" or "Decision status" or "Archive decision" => decision,
                    "Save conversation" => library.SelectedTab == conversationTab,
                    "Add note" => library.SelectedTab == knowledgeTab,
                    "Edit knowledge" or "Archive knowledge" or "Tags" => !decision,
                    _ => true
                };
        }
        library.SelectedIndexChanged += async (_, _) => { SetLibraryActions(); await RunAsync(UpdateDetailAsync); };
        SetLibraryActions();
        Render(page, container, toolbar);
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
                    MessageBox.Show(this, $"This knowledge entry changed elsewhere. Your edits are preserved. Current title: {item.Title}. Review before saving again.",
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
                    MessageBox.Show(this, $"This decision changed elsewhere. Your edits are preserved. Current title: {item.Title}; status: {item.Status}. Review before saving again.",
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

    private static void StyleEntryReader(RichTextBox box, string title, params string[] headings)
    {
        var p = UiTheme.Current;
        if (!string.IsNullOrEmpty(title) && box.Text.StartsWith(title, StringComparison.Ordinal))
        {
            box.Select(0, title.Length);
            box.SelectionFont = UiTheme.Heading(14f);
            box.SelectionColor = p.TextPrimary;
        }
        FormatRichHeadings(box, headings);
        box.Select(0, 0);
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
        var container = new SplitContainer
        {
            Dock = DockStyle.Fill,
            Orientation = Orientation.Vertical,
            SplitterWidth = 10,
            BackColor = p.Canvas
        };
        container.Panel1.BackColor = p.Canvas;
        container.Panel2.BackColor = p.Canvas;
        container.SizeChanged += (_, _) =>
        {
            var available = container.ClientSize.Width - container.SplitterWidth;
            if (available >= 440)
                container.SplitterDistance = Math.Clamp((int)(available * 0.48), 240, available - 240);
        };

        Guid? selectedEvidenceId = evidence.Count > 0 ? evidence[0].Id : null;
        SelectableRowCard? selectedEvidenceCard = null;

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
            references.Controls.Add(new Label
            {
                Text = "No evidence references yet. Add a pull request, commit, or documentation link to a task or project.",
                Width = 380,
                Height = 72,
                ForeColor = p.TextMuted,
                BackColor = p.Surface,
                Font = UiTheme.Body(9.5f)
            });
        }
        foreach (var item in evidence)
        {
            var card = new SelectableRowCard(item.Label, item.Url.ToString(), item.Kind.ToString(), "Evidence", p.Accent, p.AccentSoft);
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

        var evidenceHeader = new Panel { Dock = DockStyle.Top, Height = 44, BackColor = p.GridHeaderBack, Padding = new Padding(16, 0, 16, 0) };
        evidenceHeader.Paint += (_, e) => { using var pen = new Pen(p.Border, 1f); e.Graphics.DrawLine(pen, 0, evidenceHeader.Height - 1, evidenceHeader.Width, evidenceHeader.Height - 1); };
        var evHeadFlow = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, BackColor = p.GridHeaderBack, Padding = new Padding(0, 10, 0, 0) };
        evHeadFlow.Controls.Add(new Label { Text = "EVIDENCE REFERENCES", AutoSize = true, Font = UiTheme.Body(8.5f, FontStyle.Bold), ForeColor = p.TextSecondary, BackColor = p.GridHeaderBack, Margin = new Padding(0, 4, 8, 0) });
        evHeadFlow.Controls.Add(UiTheme.Badge(evidence.Count.ToString(CultureInfo.InvariantCulture), p.AccentSoft, p.Accent));
        evidenceHeader.Controls.Add(evHeadFlow);

        var noticeWrap = new Panel { Dock = DockStyle.Top, Height = 46, BackColor = p.Surface, Padding = new Padding(14, 10, 14, 2) };
        var notice = UiTheme.Card(new Padding(12, 6, 12, 6), accentStripe: p.Warning, elevated: true);
        notice.Dock = DockStyle.Fill;
        notice.Controls.Add(new Label
        {
            Text = "References do not automatically verify tasks — review explicitly before verifying.",
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            ForeColor = p.TextSecondary,
            BackColor = p.SurfaceElevated,
            Font = UiTheme.Caption(8.5f),
            AccessibleName = "Evidence does not automatically verify tasks"
        });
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
            timeline.Controls.Add(new Label
            {
                Text = "No project activity recorded yet.",
                Width = 380,
                Height = 68,
                ForeColor = p.TextMuted,
                BackColor = p.Surface,
                Font = UiTheme.Body(9.5f)
            });
        }
        foreach (var item in activity)
        {
            var entityName = item.EntityType.ToString();
            var stripe = entityName.Contains("Task", StringComparison.OrdinalIgnoreCase) ? p.Accent
                : entityName.Contains("Decision", StringComparison.OrdinalIgnoreCase) ? p.AiAccent
                : p.Success;
            var row = new RoundedPanel
            {
                Width = 320,
                Height = 60,
                Margin = new Padding(0, 0, 0, 8),
                Padding = new Padding(14, 8, 12, 8),
                CornerRadius = 8,
                FillColor = p.SurfaceElevated,
                BackColor = p.SurfaceElevated,
                BorderColor = p.Border,
                AccentStripeColor = stripe,
                AccessibleName = $"{item.Summary} at {UiTheme.FormatTimestamp(item.OccurredAtUtc)}"
            };
            row.Controls.Add(new Label
            {
                Text = $"{UiTheme.FormatTimestamp(item.OccurredAtUtc)}   ·   {item.EntityType}   ·   {item.Kind}",
                Dock = DockStyle.Bottom,
                Height = 18,
                AutoEllipsis = true,
                Font = UiTheme.Caption(8f),
                ForeColor = p.TextMuted,
                BackColor = p.SurfaceElevated
            });
            row.Controls.Add(new Label
            {
                Text = item.Summary,
                Dock = DockStyle.Top,
                Height = 22,
                AutoEllipsis = true,
                Font = UiTheme.Body(9.5f, FontStyle.Bold),
                ForeColor = p.TextPrimary,
                BackColor = p.SurfaceElevated
            });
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

        var tlHeader = new Panel { Dock = DockStyle.Top, Height = 44, BackColor = p.GridHeaderBack, Padding = new Padding(16, 0, 16, 0) };
        tlHeader.Paint += (_, e) => { using var pen = new Pen(p.Border, 1f); e.Graphics.DrawLine(pen, 0, tlHeader.Height - 1, tlHeader.Width, tlHeader.Height - 1); };
        var tlHeadFlow = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, BackColor = p.GridHeaderBack, Padding = new Padding(0, 10, 0, 0) };
        tlHeadFlow.Controls.Add(new Label { Text = "PROJECT TIMELINE", AutoSize = true, Font = UiTheme.Body(8.5f, FontStyle.Bold), ForeColor = p.TextSecondary, BackColor = p.GridHeaderBack, Margin = new Padding(0, 4, 8, 0) });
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
