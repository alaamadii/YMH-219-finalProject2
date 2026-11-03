namespace ProjectBrain.Domain.Planning;

/// <summary>Calculates deterministic project progress from a complete, project-scoped task snapshot.</summary>
public static class ProjectProgressCalculator
{
    public static ProjectProgress Calculate(Guid projectId, IEnumerable<ProjectTask> tasks)
    {
        PlanningValidation.ProjectId(projectId);
        ArgumentNullException.ThrowIfNull(tasks);
        var snapshot = tasks.ToList();
        if (snapshot.Any(t => t is null || t.ProjectId != projectId))
            throw new ArgumentException("All tasks must belong to the requested project.", nameof(tasks));
        if (snapshot.Select(t => t.Id).Distinct().Count() != snapshot.Count)
            throw new ArgumentException("Duplicate task IDs cannot be counted twice.", nameof(tasks));

        return new ProjectProgress(
            snapshot.Count,
            snapshot.Count(t => t.Status == TaskStatus.Planned),
            snapshot.Count(t => t.Status == TaskStatus.InProgress),
            snapshot.Count(t => t.Status == TaskStatus.Blocked),
            snapshot.Count(t => t.Status == TaskStatus.Completed),
            snapshot.Count(t => t.Status == TaskStatus.Verified));
    }
}
