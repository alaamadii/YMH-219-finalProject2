using System.Text;
using System.Globalization;
using ProjectBrain.Application.Projects;
using ProjectBrain.Domain.Projects;

namespace ProjectBrain.Desktop.Ui;

public sealed partial class MainForm
{
    private async Task ShowDashboardAsync()
    {
        var page = Page("Dashboard");
        if (selectedProjectId is null) { Render(page, Empty("Create a project to begin.")); return; }
        var dashboard = await services.Dashboard.GetAsync(RequireProject());
        var progress = dashboard.Progress;
        var body = new StringBuilder()
            .AppendLine(dashboard.Project.Name)
            .AppendLine(dashboard.Project.Description)
            .AppendLine()
            .AppendLine(CultureInfo.InvariantCulture, $"Lifecycle: {dashboard.Project.Lifecycle}    Development phase: {dashboard.DevelopmentPhase}")
            .AppendLine(CultureInfo.InvariantCulture, $"Progress: {(progress?.CompletionPercent is { } percent ? $"{percent}%" : "No tasks")}    Completed: {progress?.Completed ?? 0}    Verified: {progress?.Verified ?? 0}")
            .AppendLine(CultureInfo.InvariantCulture, $"Milestones: {dashboard.Milestones.Total}    Blockers: {dashboard.Blockers.Count}")
            .AppendLine()
            .AppendLine("WHAT'S NEXT");
        if (dashboard.NextActions.Count == 0) body.AppendLine("No recommended task yet.");
        foreach (var action in dashboard.NextActions)
            body.AppendLine(CultureInfo.InvariantCulture, $"• {action.Title} — {action.Explanation}");
        body.AppendLine().AppendLine("RECENT ACTIVITY");
        if (dashboard.RecentActivity.Count == 0) body.AppendLine("No activity yet.");
        foreach (var activity in dashboard.RecentActivity)
            body.AppendLine(CultureInfo.InvariantCulture, $"• {activity.OccurredAtUtc.LocalDateTime:g}  {activity.Summary}");
        if (!dashboard.PlanningDataComplete) body.AppendLine(dashboard.MissingDataReason);
        if (!IsCurrent(page, dashboard.Project.Id)) return;
        var text = new RichTextBox
        {
            Text = body.ToString(),
            Dock = DockStyle.Fill,
            ReadOnly = true,
            BorderStyle = BorderStyle.None,
            BackColor = page.BackColor,
            Font = new Font("Segoe UI", 11)
        };
        var toolbar = Toolbar();
        toolbar.Controls.Add(Action("Refresh dashboard", () => RunAsync(ShowDashboardAsync)));
        Render(page, text, toolbar);
    }

    private async Task ShowProjectsAsync()
    {
        var page = Page("Projects");
        var projects = await ReadPagesAsync(offset => services.Projects.SearchAsync(
            null, includeArchived: true, limit: 100, offset: offset));
        var grid = Grid();
        grid.DataSource = projects.Select(item => new
        {
            item.Name,
            item.Description,
            Lifecycle = item.Lifecycle.ToString(),
            Updated = item.UpdatedAtUtc.LocalDateTime,
            item.Id
        }).ToList();
        var toolbar = Toolbar();
        toolbar.Controls.Add(Action("New project", () => RunAsync(CreateProjectAsync)));
        toolbar.Controls.Add(Action("Edit current project", () => RunAsync(EditProjectAsync)));
        toolbar.Controls.Add(Action("Lifecycle", () => RunAsync(ChangeLifecycleAsync)));
        toolbar.Controls.Add(Action("Development phase", () => RunAsync(ChangePhaseAsync)));
        toolbar.Controls.Add(Action("Archive / restore", () => RunAsync(ToggleArchiveAsync)));
        Render(page, grid, toolbar);

        async Task<ProjectRecord> Current() => await services.Projects.GetAsync(RequireProject());
        async Task EditProjectAsync()
        {
            var project = await Current();
            using var dialog = new EntryDialog("Edit project", ("Name", project.Name, false), ("Description", project.Description, true));
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            await services.Projects.UpdateDetailsAsync(project.Id, project.Revision, dialog.Value("Name"), dialog.Value("Description"));
            await RefreshProjectsAsync();
        }
        async Task ChangeLifecycleAsync()
        {
            var project = await Current();
            var next = Choice("Project lifecycle", Enum.GetValues<ProjectLifecycle>().Where(value => value != ProjectLifecycle.Archived).Select(value => value.ToString()).ToArray());
            if (next is null) return;
            await services.Projects.ChangeLifecycleAsync(project.Id, project.Revision, Enum.Parse<ProjectLifecycle>(next));
            await RefreshProjectsAsync();
        }
        async Task ChangePhaseAsync()
        {
            var projectId = RequireProject();
            var phase = await services.Phases.GetAsync(projectId);
            var next = Choice("Development phase", Enum.GetNames<ProjectDevelopmentPhase>());
            if (next is null) return;
            await services.Phases.ChangeAsync(projectId, phase.Revision, Enum.Parse<ProjectDevelopmentPhase>(next));
            await RefreshCurrentPageAsync();
        }
        async Task ToggleArchiveAsync()
        {
            var project = await Current();
            var verb = project.Lifecycle == ProjectLifecycle.Archived ? "restore" : "archive";
            if (!Confirm($"{verb} project '{project.Name}'?")) return;
            if (project.Lifecycle == ProjectLifecycle.Archived)
                await services.Projects.RestoreAsync(project.Id, project.Revision);
            else
                await services.Projects.ArchiveAsync(project.Id, project.Revision);
            await RefreshProjectsAsync();
        }
    }

    private async Task CreateProjectAsync()
    {
        using var dialog = new EntryDialog("New project", ("Name", "", false), ("Description", "", true));
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        var project = await services.Projects.CreateAsync(dialog.Value("Name"), dialog.Value("Description"));
        selectedProjectId = project.Id;
        await RefreshProjectsAsync();
    }

    private string? Choice(string title, string[] options)
    {
        using var dialog = new Form
        {
            Text = title,
            StartPosition = FormStartPosition.CenterParent,
            Size = new Size(390, 150),
            Font = Font,
            AutoScaleMode = AutoScaleMode.Dpi
        };
        var combo = new ComboBox { Dock = DockStyle.Top, DropDownStyle = ComboBoxStyle.DropDownList, Margin = new Padding(12) };
        combo.Items.AddRange(options);
        if (combo.Items.Count > 0) combo.SelectedIndex = 0;
        var button = new Button { Text = "Apply", DialogResult = DialogResult.OK, Dock = DockStyle.Bottom };
        dialog.Controls.Add(combo);
        dialog.Controls.Add(button);
        dialog.AcceptButton = button;
        return dialog.ShowDialog(this) == DialogResult.OK ? combo.SelectedItem?.ToString() : null;
    }
}
