using Microsoft.EntityFrameworkCore;
using ProjectBrain.Application.Onboarding;
using ProjectBrain.Domain.Activity;
using ProjectBrain.Domain.Projects;
using ProjectBrain.Infrastructure.Persistence;

namespace ProjectBrain.Infrastructure.Onboarding;

/// <summary>Validates and imports exactly one package as a new project identity.</summary>
public sealed class SqliteOnboardingImportService(IDbContextFactory<ProjectBrainDbContext> factory)
    : IOnboardingImportService
{
    public async Task<OnboardingImportResult> ImportAsync(
        OnboardingPackage package,
        CancellationToken cancellationToken = default)
    {
        var findings = OnboardingPackageValidator.Validate(package);
        if (findings.Count > 0)
            throw new InvalidDataException("Import contains recognized secret risks; sanitize and preview it first.");

        var importedProjectId = Guid.NewGuid();
        var milestoneIds = package.Milestones.ToDictionary(item => item.Id, _ => Guid.NewGuid());
        var taskIds = package.Tasks.ToDictionary(item => item.Id, _ => Guid.NewGuid());
        var knowledgeIds = package.Knowledge.ToDictionary(item => item.Id, _ => Guid.NewGuid());
        var decisionIds = package.Decisions.ToDictionary(item => item.Id, _ => Guid.NewGuid());
        var evidenceIds = package.Evidence.ToDictionary(item => item.Id, _ => Guid.NewGuid());

        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        db.Projects.Add(new ProjectRow
        {
            Id = importedProjectId,
            Name = package.Project.Name,
            Description = package.Project.Description,
            Lifecycle = (int)package.Project.Lifecycle,
            CreatedAtUtc = package.Project.CreatedAtUtc,
            UpdatedAtUtc = package.Project.UpdatedAtUtc,
            Revision = 1
        });
        db.ProjectDevelopmentPhases.Add(new ProjectDevelopmentPhaseRow
        {
            ProjectId = importedProjectId,
            Phase = (int)(package.Project.DevelopmentPhase ?? ProjectDevelopmentPhase.Unknown),
            UpdatedAtUtc = package.Project.DevelopmentPhaseUpdatedAtUtc ?? package.Project.CreatedAtUtc,
            Revision = 1
        });
        db.Milestones.AddRange(package.Milestones.Select(item => new MilestoneRow
        {
            Id = milestoneIds[item.Id],
            ProjectId = importedProjectId,
            Title = item.Title,
            Description = item.Description,
            Status = (int)item.Status,
            DueAtUtc = item.DueAtUtc,
            CreatedAtUtc = item.CreatedAtUtc,
            UpdatedAtUtc = item.UpdatedAtUtc,
            Revision = 1
        }));
        db.Tasks.AddRange(package.Tasks.Select(item => new TaskRow
        {
            Id = taskIds[item.Id],
            ProjectId = importedProjectId,
            MilestoneId = item.MilestoneId.HasValue ? milestoneIds[item.MilestoneId.Value] : null,
            Title = item.Title,
            Description = item.Description,
            Status = (int)item.Status,
            Priority = (int)item.Priority,
            BlockReason = item.BlockReason,
            DueAtUtc = item.DueAtUtc,
            CreatedAtUtc = item.CreatedAtUtc,
            UpdatedAtUtc = item.UpdatedAtUtc,
            Revision = 1
        }));
        db.TaskDependencies.AddRange(package.Dependencies.Select(item => new TaskDependencyRow
        {
            ProjectId = importedProjectId,
            TaskId = taskIds[item.TaskId],
            PrerequisiteId = taskIds[item.PrerequisiteId]
        }));
        db.Knowledge.AddRange(package.Knowledge.Select(item => new KnowledgeRow
        {
            Id = knowledgeIds[item.Id],
            ProjectId = importedProjectId,
            Title = item.Title,
            Content = item.Content,
            CreatedAtUtc = item.CreatedAtUtc,
            UpdatedAtUtc = item.UpdatedAtUtc,
            Revision = 1
        }));
        db.KnowledgeTags.AddRange((package.KnowledgeTags ?? []).Select(item => new KnowledgeTagRow
        {
            ProjectId = importedProjectId,
            KnowledgeId = knowledgeIds[item.KnowledgeId],
            Name = item.Name
        }));
        db.Decisions.AddRange(package.Decisions.Select(item => new DecisionRow
        {
            Id = decisionIds[item.Id],
            ProjectId = importedProjectId,
            Title = item.Title,
            Context = item.Context,
            Rationale = item.Rationale,
            Alternatives = item.Alternatives,
            Consequences = item.Consequences,
            Status = (int)item.Status,
            CreatedAtUtc = item.CreatedAtUtc,
            UpdatedAtUtc = item.UpdatedAtUtc,
            Revision = 1
        }));
        db.Evidence.AddRange(package.Evidence.Select(item => new EvidenceRow
        {
            Id = evidenceIds[item.Id],
            ProjectId = importedProjectId,
            TaskId = item.TaskId.HasValue ? taskIds[item.TaskId.Value] : null,
            Kind = (int)item.Kind,
            Label = item.Label,
            Url = item.Url,
            CreatedAtUtc = item.CreatedAtUtc
        }));
        db.ActivityEvents.Add(SqliteActivityEventStore.Row(
            importedProjectId,
            ActivityKind.Imported,
            ActivityEntityType.OnboardingPackage,
            importedProjectId,
            ActivityOrigin.Import,
            "Project imported from an onboarding package.",
            DateTimeOffset.UtcNow));

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new OnboardingImportResult(
            package.Project.Id,
            importedProjectId,
            package.Milestones.Count,
            package.Tasks.Count,
            package.Knowledge.Count,
            package.KnowledgeTags?.Count ?? 0,
            package.Decisions.Count,
            package.Evidence.Count);
    }
}
