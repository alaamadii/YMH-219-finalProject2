namespace ProjectBrain.Domain.Planning;

public enum BoardColumn { Backlog, ToDo, InProgress, Blocked, Done }

public sealed record TaskPlan(DateOnly? StartDate = null, decimal? EstimatedHours = null,
    string Notes = "", string Checklist = "", bool Backlog = false)
{
    public IEnumerable<(string Title, bool Done)> Subtasks()
    {
        foreach (var line in Checklist.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            var done = line.StartsWith("[x]", StringComparison.OrdinalIgnoreCase);
            yield return (done || line.StartsWith("[ ]", StringComparison.Ordinal) ? line[3..].Trim() : line, done);
        }
    }

    public TaskPlan ToggleSubtask(int index)
    {
        var items = Subtasks().ToArray();
        if (index < 0 || index >= items.Length) throw new ArgumentOutOfRangeException(nameof(index));
        return this with
        {
            Checklist = string.Join(Environment.NewLine, items.Select((item, i) =>
                $"{(item.Done != (i == index) ? "[x]" : "[ ]")} {item.Title}"))
        };
    }

    public void Validate(DateTimeOffset? due)
    {
        if (EstimatedHours is <= 0) throw new ArgumentException("Estimated hours must be positive or blank.");
        if (due.HasValue && StartDate > DateOnly.FromDateTime(due.Value.LocalDateTime))
            throw new ArgumentException("Start date cannot follow the deadline.");
        if (Subtasks().Any(s => s.Title.Length is 0 or > 160))
            throw new ArgumentException("Each subtask needs a title of 1–160 characters.");
    }

    public BoardColumn Column(TaskStatus status) => status switch
    {
        TaskStatus.Planned => Backlog ? BoardColumn.Backlog : BoardColumn.ToDo,
        TaskStatus.InProgress => BoardColumn.InProgress,
        TaskStatus.Blocked => BoardColumn.Blocked,
        TaskStatus.Completed or TaskStatus.Verified => BoardColumn.Done,
        _ => throw new ArgumentOutOfRangeException(nameof(status))
    };
}
