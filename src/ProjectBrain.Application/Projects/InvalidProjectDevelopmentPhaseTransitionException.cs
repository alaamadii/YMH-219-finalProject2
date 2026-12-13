using ProjectBrain.Domain.Projects;

namespace ProjectBrain.Application.Projects;

public sealed class InvalidProjectDevelopmentPhaseTransitionException(
    ProjectDevelopmentPhase current,
    ProjectDevelopmentPhase next,
    Exception innerException)
    : InvalidOperationException($"Development phase cannot change from {current} to {next}.", innerException)
{
    public ProjectDevelopmentPhase Current { get; } = current;
    public ProjectDevelopmentPhase Next { get; } = next;
}
