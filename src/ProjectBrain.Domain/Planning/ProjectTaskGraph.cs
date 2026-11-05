namespace ProjectBrain.Domain.Planning;

/// <summary>
/// In-memory project-scoped task dependency graph.
/// An edge (task, prerequisite) means task requires prerequisite.
/// Persistence is handled by Infrastructure; application orchestration remains separate.
/// </summary>
public sealed class ProjectTaskGraph
{
    private readonly Dictionary<Guid, ProjectTask> _tasks;
    private readonly Dictionary<Guid, HashSet<Guid>> _dependencies;

    public Guid ProjectId { get; }

    public ProjectTaskGraph(Guid projectId, IEnumerable<ProjectTask> tasks, IEnumerable<(Guid TaskId, Guid PrerequisiteId)>? dependencies = null)
    {
        ProjectId = PlanningValidation.ProjectId(projectId);
        ArgumentNullException.ThrowIfNull(tasks);
        var list = tasks.ToList();
        if (list.Any(task => task is null || task.ProjectId != ProjectId))
            throw new ArgumentException("Every task must belong to the graph's project.", nameof(tasks));
        if (list.Select(t => t.Id).Distinct().Count() != list.Count)
            throw new ArgumentException("Duplicate task IDs are not allowed.", nameof(tasks));
        _tasks = list.ToDictionary(t => t.Id);
        _dependencies = list.ToDictionary(t => t.Id, _ => new HashSet<Guid>());
        if (dependencies is not null)
        {
            foreach (var (taskId, prerequisiteId) in dependencies)
            {
                RequireTask(taskId);
                RequireTask(prerequisiteId);
                if (taskId == prerequisiteId)
                    throw new InvalidOperationException("A task cannot depend on itself.");
                _dependencies[taskId].Add(prerequisiteId);
            }
            ValidateAcyclic();
        }
    }

    public void AddDependency(Guid taskId, Guid prerequisiteId)
    {
        RequireTask(taskId);
        RequireTask(prerequisiteId);
        if (taskId == prerequisiteId)
            throw new InvalidOperationException("A task cannot depend on itself.");
        if (_dependencies[taskId].Contains(prerequisiteId)) return;
        if (HasPath(prerequisiteId, taskId))
            throw new InvalidOperationException("Dependency would create a cycle.");
        _dependencies[taskId].Add(prerequisiteId);
    }

    public void RemoveDependency(Guid taskId, Guid prerequisiteId)
    {
        RequireTask(taskId);
        RequireTask(prerequisiteId);
        _dependencies[taskId].Remove(prerequisiteId);
    }

    public IReadOnlyCollection<Guid> GetPrerequisites(Guid taskId)
    {
        RequireTask(taskId);
        return Array.AsReadOnly(_dependencies[taskId].OrderBy(id => id).ToArray());
    }

    public bool IsReady(Guid taskId)
    {
        var task = RequireTask(taskId);
        return task.Status is TaskStatus.Planned or TaskStatus.InProgress
            && _dependencies[taskId].All(id => _tasks[id].Status is TaskStatus.Completed or TaskStatus.Verified);
    }

    private ProjectTask RequireTask(Guid id)
        => _tasks.TryGetValue(id, out var task) ? task : throw new ArgumentException("Unknown task in this project.", nameof(id));

    private bool HasPath(Guid start, Guid destination)
    {
        var visited = new HashSet<Guid>();
        var pending = new Stack<Guid>();
        pending.Push(start);
        while (pending.Count > 0)
        {
            var current = pending.Pop();
            if (current == destination) return true;
            if (!visited.Add(current)) continue;
            foreach (var prerequisite in _dependencies[current])
                pending.Push(prerequisite);
        }
        return false;
    }

    private void ValidateAcyclic()
    {
        var incomingEdges = _tasks.Keys.ToDictionary(id => id, _ => 0);
        foreach (var prerequisites in _dependencies.Values)
            foreach (var prerequisiteId in prerequisites)
                incomingEdges[prerequisiteId]++;

        var ready = new Queue<Guid>(incomingEdges.Where(pair => pair.Value == 0).Select(pair => pair.Key));
        var visited = 0;
        while (ready.TryDequeue(out var taskId))
        {
            visited++;
            foreach (var prerequisiteId in _dependencies[taskId])
            {
                incomingEdges[prerequisiteId]--;
                if (incomingEdges[prerequisiteId] == 0)
                    ready.Enqueue(prerequisiteId);
            }
        }

        if (visited != _tasks.Count)
            throw new InvalidOperationException("Persisted dependency graph contains a cycle.");
    }
}
