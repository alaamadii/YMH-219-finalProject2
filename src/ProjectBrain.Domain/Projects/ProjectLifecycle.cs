namespace ProjectBrain.Domain.Projects;

/// <summary>Lifecycle of a software project, independent of task completion.</summary>
public enum ProjectLifecycle
{
    Planned = 0,
    Active = 1,
    OnHold = 2,
    Completed = 3,
    Archived = 4
}
