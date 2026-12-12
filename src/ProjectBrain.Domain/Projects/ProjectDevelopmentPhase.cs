namespace ProjectBrain.Domain.Projects;

/// <summary>Software-delivery phase, independent of the project's lifecycle.</summary>
public enum ProjectDevelopmentPhase
{
    Unknown = 0,
    Requirements = 1,
    Design = 2,
    Implementation = 3,
    Testing = 4
}
