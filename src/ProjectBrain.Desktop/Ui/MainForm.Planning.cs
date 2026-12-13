using ProjectBrain.Application.Planning;
using ProjectBrain.Application.Projects;
using ProjectBrain.Domain.Planning;
using PlanningTaskStatus = ProjectBrain.Domain.Planning.TaskStatus;

namespace ProjectBrain.Desktop.Ui;

public sealed partial class MainForm
{
    private string planningQuery = "";
    private string planningStatus = "All statuses";

    private async Task ShowPlanningAsync()
    {
        var page = Page("Tasks & milestones");
        if (selectedProjectId is null) { Render(page, Empty("Select a project to manage tasks.")); return; }
        var projectId = RequireProject();
        var milestones = await ReadPagesAsync(offset => services.Planning.ListMilestonesAsync(projectId, 100, offset));
        var tasks = await ReadPagesAsync(offset => services.Planning.ListTasksAsync(projectId, 100, offset));
        var filteredMilestones = milestones.Where(item =>
            string.IsNullOrWhiteSpace(planningQuery) ||
            item.Title.Contains(planningQuery, StringComparison.OrdinalIgnoreCase) ||
            item.Description.Contains(planningQuery, StringComparison.OrdinalIgnoreCase)).ToArray();
        var filteredTasks = tasks.Where(item =>
            (string.IsNullOrWhiteSpace(planningQuery) || item.Title.Contains(planningQuery, StringComparison.OrdinalIgnoreCase) || item.Description.Contains(planningQuery, StringComparison.OrdinalIgnoreCase)) &&
            (planningStatus == "All statuses" || item.Status.ToString() == planningStatus)).ToArray();
        if (!IsCurrent(page, projectId)) return;
        var container = VerticalSections();
        var milestoneGrid = Grid();
        milestoneGrid.DataSource = filteredMilestones.Select(item => new
        {
            item.Title,
            item.Description,
            Status = item.Status.ToString(),
            Due = item.DueAtUtc?.LocalDateTime,
            item.Id
        }).ToList();
        var taskGrid = Grid();
        taskGrid.DataSource = filteredTasks.Select(item => new
        {
            item.Title,
            Status = item.Status.ToString(),
            Priority = item.Priority.ToString(),
            item.BlockReason,
            Due = item.DueAtUtc?.LocalDateTime,
            item.Id
        }).ToList();
        container.Panel1.Controls.Add(milestoneGrid);
        container.Panel2.Controls.Add(taskGrid);
        var toolbar = Toolbar();
        var search = new TextBox { Width = 150, PlaceholderText = "Search plan", Text = planningQuery };
        search.KeyDown += async (_, args) =>
        {
            if (args.KeyCode != Keys.Enter) return;
            args.SuppressKeyPress = true;
            planningQuery = search.Text.Trim();
            await RunAsync(ShowPlanningAsync);
        };
        toolbar.Controls.Add(search);
        var statusFilter = new ComboBox { Width = 125, DropDownStyle = ComboBoxStyle.DropDownList };
        statusFilter.Items.AddRange(AllStatuses.Concat(Enum.GetNames<PlanningTaskStatus>()).ToArray());
        statusFilter.SelectedItem = planningStatus;
        statusFilter.SelectedIndexChanged += async (_, _) =>
        {
            if (renderingPage) return;
            planningStatus = statusFilter.SelectedItem?.ToString() ?? "All statuses";
            await RunAsync(ShowPlanningAsync);
        };
        toolbar.Controls.Add(statusFilter);
        toolbar.Controls.Add(Action("New milestone", () => RunAsync(NewMilestoneAsync)));
        toolbar.Controls.Add(Action("Edit milestone", () => RunAsync(EditMilestoneAsync)));
        toolbar.Controls.Add(Action("Milestone status", () => RunAsync(MilestoneStatusAsync)));
        toolbar.Controls.Add(Action("New task", () => RunAsync(NewTaskAsync)));
        toolbar.Controls.Add(Action("Edit task", () => RunAsync(EditTaskAsync)));
        toolbar.Controls.Add(Action("Task status", () => RunAsync(TaskStatusAsync)));
        toolbar.Controls.Add(Action("Dependency", () => RunAsync(DependencyAsync)));
        toolbar.Controls.Add(Action("Assign milestone", () => RunAsync(AssignMilestoneAsync)));
        toolbar.Controls.Add(Action("Archive milestone", () => RunAsync(ArchiveMilestoneAsync)));
        toolbar.Controls.Add(Action("Archive task", () => RunAsync(ArchiveTaskAsync)));
        toolbar.Controls.Add(Action("Restore archived", () => RunAsync(RestorePlanningAsync)));
        Render(page, container, toolbar);

        MilestoneRecord SelectedMilestone() => milestones.First(item => item.Id == SelectedId(milestoneGrid));
        TaskSnapshot SelectedTask() => tasks.First(item => item.Id == SelectedId(taskGrid));
        async Task Reload() => await ShowPlanningAsync();

        async Task NewMilestoneAsync()
        {
            using var dialog = new EntryDialog("New milestone", ("Title", "", false), ("Description", "", true), ("Due date (YYYY-MM-DD, optional)", "", false));
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            await services.Planning.CreateMilestoneAsync(projectId, dialog.Value("Title"), dialog.Value("Description"), ParseDue(dialog.Value("Due date (YYYY-MM-DD, optional)")));
            await Reload();
        }
        async Task EditMilestoneAsync()
        {
            var item = SelectedMilestone();
            using var dialog = new EntryDialog("Edit milestone", ("Title", item.Title, false), ("Description", item.Description, true),
                ("Due date (YYYY-MM-DD, optional)", item.DueAtUtc?.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture) ?? "", false));
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            await services.Planning.UpdateMilestoneAsync(projectId, item.Id, item.Revision, dialog.Value("Title"), dialog.Value("Description"), ParseDue(dialog.Value("Due date (YYYY-MM-DD, optional)")));
            await Reload();
        }
        async Task MilestoneStatusAsync()
        {
            var item = SelectedMilestone();
            var choice = Choice("Milestone status", Enum.GetNames<MilestoneStatus>());
            if (choice is null) return;
            await services.Planning.ChangeMilestoneStatusAsync(projectId, item.Id, item.Revision, Enum.Parse<MilestoneStatus>(choice));
            await Reload();
        }
        async Task NewTaskAsync()
        {
            using var dialog = new EntryDialog("New task", ("Title", "", false), ("Description", "", true), ("Due date (YYYY-MM-DD, optional)", "", false));
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            var priority = Choice("Priority", Enum.GetNames<TaskPriority>());
            if (priority is null) return;
            await services.Planning.CreateTaskAsync(projectId, dialog.Value("Title"), dialog.Value("Description"), Enum.Parse<TaskPriority>(priority), ParseDue(dialog.Value("Due date (YYYY-MM-DD, optional)")));
            await Reload();
        }
        async Task EditTaskAsync()
        {
            var item = SelectedTask();
            using var dialog = new EntryDialog("Edit task", ("Title", item.Title, false), ("Description", item.Description, true),
                ("Due date (YYYY-MM-DD, optional)", item.DueAtUtc?.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture) ?? "", false));
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            var priority = Choice("Priority", Enum.GetNames<TaskPriority>());
            if (priority is null) return;
            await services.Planning.UpdateTaskAsync(projectId, item.Id, item.Revision, dialog.Value("Title"), dialog.Value("Description"), Enum.Parse<TaskPriority>(priority), ParseDue(dialog.Value("Due date (YYYY-MM-DD, optional)")));
            await Reload();
        }
        async Task TaskStatusAsync()
        {
            var item = SelectedTask();
            var choice = Choice("Task status", Enum.GetNames<PlanningTaskStatus>());
            if (choice is null) return;
            string? reason = null;
            if (choice == nameof(PlanningTaskStatus.Blocked))
            {
                using var dialog = new EntryDialog("Blocker", ("Reason", item.BlockReason ?? "", true));
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                reason = dialog.Value("Reason");
            }
            if (choice == nameof(PlanningTaskStatus.Verified) && !Confirm("Verify this task? Evidence alone does not verify completion.")) return;
            await services.Planning.ChangeTaskStatusAsync(projectId, item.Id, item.Revision, Enum.Parse<PlanningTaskStatus>(choice), reason);
            await Reload();
        }
        async Task AssignMilestoneAsync()
        {
            var item = SelectedTask();
            var options = NoMilestone.Concat(milestones.Select(m => $"{m.Title} [{m.Id}]")).ToArray();
            var choice = Choice("Assign milestone", options);
            if (choice is null) return;
            Guid? milestoneId = choice == "(None)" ? null : Guid.Parse(choice[(choice.LastIndexOf('[') + 1)..^1]);
            await services.Planning.AssignMilestoneAsync(projectId, item.Id, item.Revision, milestoneId);
            await Reload();
        }
        async Task DependencyAsync()
        {
            var item = SelectedTask();
            var dependencies = await services.Planning.ListDependenciesAsync(projectId);
            var options = tasks.Where(task => task.Id != item.Id).Select(task => $"{task.Title} [{task.Id}]").ToArray();
            if (options.Length == 0) throw new InvalidOperationException("Create another task before adding a dependency.");
            var choice = Choice("Prerequisite task", options);
            if (choice is null) return;
            var prerequisiteId = Guid.Parse(choice[(choice.LastIndexOf('[') + 1)..^1]);
            if (dependencies.Any(dep => dep.TaskId == item.Id && dep.PrerequisiteId == prerequisiteId))
            {
                if (Confirm("Remove this dependency?")) await services.Planning.RemoveDependencyAsync(projectId, item.Id, prerequisiteId);
            }
            else
            {
                await services.Planning.AddDependencyAsync(projectId, item.Id, prerequisiteId);
            }
            await Reload();
        }
        async Task ArchiveMilestoneAsync()
        {
            var item = SelectedMilestone();
            if (!Confirm($"Archive milestone '{item.Title}'?")) return;
            await services.Archive.ArchiveAsync(projectId, ProjectContentType.Milestone, item.Id);
            await Reload();
        }
        async Task ArchiveTaskAsync()
        {
            var item = SelectedTask();
            if (!Confirm($"Archive task '{item.Title}'?")) return;
            await services.Archive.ArchiveAsync(projectId, ProjectContentType.Task, item.Id);
            await Reload();
        }
        async Task RestorePlanningAsync()
        {
            var archived = (await services.Archive.ListArchivedAsync(projectId))
                .Where(item => item.Type is ProjectContentType.Milestone or ProjectContentType.Task).ToArray();
            if (archived.Length == 0) throw new InvalidOperationException("No archived milestones or tasks.");
            var choice = Choice("Restore archived content", archived.Select(item => $"{item.Type}: {item.Label} [{item.Id}]").ToArray());
            if (choice is null || !Confirm($"Restore {choice}?")) return;
            var id = Guid.Parse(choice[(choice.LastIndexOf('[') + 1)..^1]);
            var item = archived.First(row => row.Id == id);
            await services.Archive.RestoreAsync(projectId, item.Type, id);
            await Reload();
        }
    }

    private static Guid SelectedId(DataGridView grid)
    {
        if (grid.CurrentRow?.Cells["Id"].Value is Guid id) return id;
        throw new InvalidOperationException("Select a row first.");
    }

    private static DateTimeOffset? ParseDue(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        if (!DateOnly.TryParseExact(value, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture,
            System.Globalization.DateTimeStyles.None, out var date))
            throw new ArgumentException("Enter a due date as YYYY-MM-DD.");
        return new DateTimeOffset(date.ToDateTime(TimeOnly.MinValue), TimeZoneInfo.Local.GetUtcOffset(date.ToDateTime(TimeOnly.MinValue))).ToUniversalTime();
    }
}
