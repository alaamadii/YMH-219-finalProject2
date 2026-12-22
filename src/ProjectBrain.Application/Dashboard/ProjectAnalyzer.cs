using ProjectBrain.Application.Knowledge;
using ProjectBrain.Application.Planning;
using ProjectBrain.Application.Projects;
using ProjectBrain.Domain.Planning;
using ProjectBrain.Domain.Projects;
using Status = ProjectBrain.Domain.Planning.TaskStatus;

namespace ProjectBrain.Application.Dashboard;

public enum RiskLevel { Low, Medium, High, Critical }
public enum AnalysisTarget { Project, Task, Milestone, Memory }
public sealed record Finding(AnalysisTarget Target, Guid Id, string Title, string Reason, int Rank = 0);
public sealed record MilestoneAnalysis(Guid Id, string Title, int Finished, int Total, int Percent, bool Overdue);
public sealed record HealthPenalty(string Reason, int Points);
public sealed record ProjectAnalysis(ProjectDashboard Dashboard, DateOnly AsOf, int? Health, RiskLevel? Risk,
    int OverdueTasks, int OpenProblems, int CriticalProblems, decimal KnownRemainingHours, int MissingEstimates,
    IReadOnlyList<MilestoneAnalysis> Milestones, IReadOnlyList<HealthPenalty> Penalties,
    IReadOnlyList<Finding> Issues, IReadOnlyList<Finding> Actions);

/// <summary>Read-only analysis of saved project data. Dates use the desktop's local calendar.</summary>
public sealed class ProjectAnalyzer(ProjectDashboardService dashboard, IProjectSetupStore setup,
    KnowledgeWorkspaceService knowledge, TimeProvider? clock = null)
{
    private readonly TimeProvider time = clock ?? TimeProvider.System;

    public async Task<(ProjectAnalysis Analysis, IReadOnlyList<ProjectMemory> Memories)> AnalyzeAsync(
        Guid projectId, CancellationToken cancellationToken = default)
    {
        var snapshot = await ReadContextAsync(projectId, cancellationToken);
        return (snapshot.Analysis, snapshot.Memories);
    }

    public async Task<(ProjectAnalysis Analysis, IReadOnlyList<ProjectMemory> Memories, SavedSetup Setup,
        IReadOnlyList<TaskSnapshot> Tasks)> ReadContextAsync(Guid projectId, CancellationToken cancellationToken = default)
    {
        var data = await dashboard.ReadAsync(projectId, 20, 5, true, cancellationToken);
        var memories = await knowledge.MemoriesAsync(projectId, cancellationToken: cancellationToken);
        var saved = await setup.LoadSetupAsync(projectId, cancellationToken);
        return (Evaluate(data.Dashboard, data.Tasks, data.Milestones, data.Dependencies, data.Eligible, memories,
            saved.Value.Details.Deadline, DateOnly.FromDateTime(time.GetLocalNow().DateTime)), memories, saved, data.Tasks);
    }

    public static RiskLevel RiskFor(int score) => score switch
    {
        < 0 or > 100 => throw new ArgumentOutOfRangeException(nameof(score)),
        < 40 => RiskLevel.Critical,
        < 60 => RiskLevel.High,
        < 80 => RiskLevel.Medium,
        _ => RiskLevel.Low
    };

    private static ProjectAnalysis Evaluate(ProjectDashboard snapshot, IReadOnlyList<TaskSnapshot> tasks,
        IReadOnlyList<MilestoneRecord> milestones, IReadOnlyList<TaskDependency> dependencies,
        IReadOnlyList<NextAction> nextActions, IReadOnlyList<ProjectMemory> memories, DateOnly? deadline, DateOnly today)
    {
        var project = snapshot.Project;
        var issues = new List<Finding>();
        var actions = new List<Finding>();
        var penalties = new List<HealthPenalty>();
        var open = tasks.Where(t => t.Column != BoardColumn.Done).ToDictionary(t => t.Id);
        var waiting = dependencies.Where(d => open.ContainsKey(d.TaskId) && open.ContainsKey(d.PrerequisiteId))
            .ToLookup(d => d.PrerequisiteId, d => d.TaskId);
        var problems = memories.Where(m => m.Unresolved).ToArray();
        var critical = problems.Count(m => m.Value.Metadata.Importance == MemoryImportance.Critical);
        var byMilestone = tasks.Where(t => t.MilestoneId.HasValue).ToLookup(t => t.MilestoneId!.Value);
        var results = new List<MilestoneAnalysis>();
        var overdue = open.Values.Count(t => t.IsOverdue(today));
        var blocked = open.Values.Count(t => t.Status == Status.Blocked);
        var missing = open.Values.Count(t => !t.Plan.EstimatedHours.HasValue);
        var hours = open.Values.Sum(t => t.Plan.EstimatedHours ?? 0);
        var archived = project.Lifecycle == ProjectLifecycle.Archived;
        var active = project.Lifecycle is ProjectLifecycle.Active or ProjectLifecycle.Planned;

        (string Text, int Weight) Urgency(DateOnly? date)
        {
            if (!date.HasValue) return ("", 0);
            var days = date.Value.DayNumber - today.DayNumber;
            return days switch
            {
                < 0 => ($"Overdue by {-days} day(s), due {date:yyyy-MM-dd}.", 40),
                <= 7 => ($"Due {date:yyyy-MM-dd} ({days} days left).", 20 - days),
                _ => ("", 0)
            };
        }

        foreach (var milestone in milestones)
        {
            var progress = milestone.Progress(byMilestone[milestone.Id], today);
            results.Add(new(milestone.Id, milestone.Title, progress.Done, progress.Total, progress.Percent, progress.Overdue));
            if (progress.Total == 0 ? milestone.Status == MilestoneStatus.Completed : progress.Done == progress.Total) continue;
            var due = Urgency(milestone.DueAtUtc is { } date ? DateOnly.FromDateTime(date.LocalDateTime) : null);
            if (due.Weight == 0) continue;
            var item = new Finding(AnalysisTarget.Milestone, milestone.Id, milestone.Title,
                $"{due.Text} Review scope: {progress.Done}/{progress.Total} linked tasks finished.", due.Weight + 12);
            issues.Add(item);
            actions.Add(item);
        }

        var eligible = nextActions.ToDictionary(a => a.TaskId);
        foreach (var task in open.Values)
        {
            var due = Urgency(task.DueAtUtc is { } date ? DateOnly.FromDateTime(date.LocalDateTime) : null);
            var count = waiting[task.Id].Count();
            var impact = count == 0 ? "" : $"Prerequisite for {count} unfinished task(s).";
            var blocker = task.Status == Status.Blocked ? $"Blocked: {task.BlockReason}" : "";
            var reason = $"{due.Text} {impact} {blocker}".Trim();
            if (reason.Length > 0) issues.Add(new(AnalysisTarget.Task, task.Id, task.Title, reason));
            if (!eligible.TryGetValue(task.Id, out var action)) continue;
            var rank = 10 + (int)task.Priority * 10 + due.Weight + Math.Min(30, count * 10) +
                (task.Status == Status.Blocked ? 15 : task.Status == Status.InProgress ? 5 : 0);
            actions.Add(new(AnalysisTarget.Task, task.Id, task.Title,
                $"{action.Explanation} {due.Text} {impact}".Trim(), rank));
        }

        foreach (var problem in problems)
        {
            var importance = problem.Value.Metadata.Importance;
            var item = new Finding(AnalysisTarget.Memory, problem.Id, problem.Value.Title,
                $"Resolve this open {importance} problem recorded {problem.UpdatedAtUtc.LocalDateTime:yyyy-MM-dd}.",
                importance == MemoryImportance.Critical ? 130 : 20 + (int)importance * 15);
            issues.Add(item);
            actions.Add(item);
        }

        var projectDue = active ? Urgency(deadline) : (Text: "", Weight: 0);
        var idleDays = today.DayNumber - DateOnly.FromDateTime(snapshot.LastUpdatedAtUtc.LocalDateTime).DayNumber;
        var inactive = active && idleDays >= 14 && (open.Count > 0 || problems.Length > 0 ||
            results.Any(m => m.Finished < m.Total) || milestones.Any(m => m.Status != MilestoneStatus.Completed && !byMilestone[m.Id].Any()));
        if (projectDue.Weight > 0 || inactive)
        {
            var reason = $"{projectDue.Text} {(inactive ? $"No recorded activity for {idleDays} days." : "")}".Trim();
            var item = new Finding(AnalysisTarget.Project, project.Id, project.Name,
                $"Review the project schedule. {reason}", projectDue.Weight + 15);
            issues.Add(item);
            actions.Add(item);
        }

        void Deduct(string reason, int count, int weight, int cap)
        {
            if (count > 0) penalties.Add(new($"{count} {reason}", Math.Min(cap, count * weight)));
        }
        Deduct("overdue tasks", overdue, 8, 32);
        Deduct("blocked tasks", blocked, 10, 30);
        Deduct("overdue milestones", results.Count(m => m.Overdue), 8, 16);
        Deduct("critical problems", critical, 25, 50);
        Deduct("other open problems", problems.Length - critical, 4, 12);
        if (active && deadline < today) penalties.Add(new("Project deadline passed", 15));
        if (inactive) penalties.Add(new("Inactive for 14+ days", 10));
        var rated = !archived && (tasks.Count + milestones.Count + problems.Length > 0 || active && deadline.HasValue);
        int? health = rated ? Math.Max(0, 100 - penalties.Sum(p => p.Points)) : null;
        return new(snapshot, today, health, health.HasValue ? RiskFor(health.Value) : null,
            overdue, problems.Length, critical, hours, missing, results, rated ? penalties : [],
            archived ? [] : issues.OrderBy(i => i.Target).ThenBy(i => i.Id).ToArray(),
            archived ? [] : actions.OrderByDescending(a => a.Rank).ThenBy(a => a.Title, StringComparer.OrdinalIgnoreCase)
                .ThenBy(a => a.Id).ToArray());
    }
}
