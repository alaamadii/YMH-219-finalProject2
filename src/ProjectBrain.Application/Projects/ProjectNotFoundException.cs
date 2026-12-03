namespace ProjectBrain.Application.Projects;

public sealed class ProjectNotFoundException(Guid projectId)
    : InvalidOperationException($"Project '{projectId}' was not found.")
{
    public Guid ProjectId { get; } = projectId;
}
