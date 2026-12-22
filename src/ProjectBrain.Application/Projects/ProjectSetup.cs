using ProjectBrain.Domain.Projects;

namespace ProjectBrain.Application.Projects;

public sealed record ProjectDetails(
    string Objectives = "", string ProjectType = "", DateOnly? StartDate = null, DateOnly? Deadline = null,
    string Languages = "", string Frameworks = "", string Database = "", string Architecture = "", string Tools = "",
    string Requirements = "", string PlannedFeatures = "", string CompletedFeatures = "",
    string KnownProblems = "", string Constraints = "", string Priorities = "", string CurrentFocus = "",
    string NextObjectives = "");

public sealed record ProjectSetup(string Name, string Description, ProjectDevelopmentPhase Phase, ProjectDetails Details)
{
    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(Name) || Name.Trim().Length > SoftwareProject.MaxNameLength)
            throw new ArgumentException($"Enter a project name of 1–{SoftwareProject.MaxNameLength} characters.");
        if (Description.Trim().Length > SoftwareProject.MaxDescriptionLength)
            throw new ArgumentException($"Description cannot exceed {SoftwareProject.MaxDescriptionLength} characters.");
        if (Details.Deadline < Details.StartDate)
            throw new ArgumentException("Deadline must be on or after the start date.");
        if (!Enum.IsDefined(Phase)) throw new ArgumentException("Choose a valid development phase.");
    }
}

public sealed record SavedSetup(Guid ProjectId, long Revision, long PhaseRevision, ProjectSetup Value);

public interface IProjectSetupStore
{
    Task<SavedSetup> LoadSetupAsync(Guid id, CancellationToken cancellationToken = default);
    Task<Guid> SaveSetupAsync(ProjectSetup setup, SavedSetup? original = null, CancellationToken cancellationToken = default);
}
