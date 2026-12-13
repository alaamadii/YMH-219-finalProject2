using ProjectBrain.Application.Planning;
using ProjectBrain.Application.Prompts;
using ProjectBrain.Domain.Knowledge;
using ProjectBrain.Domain.Planning;
using ProjectBrain.Domain.Projects;

namespace ProjectBrain.Application.Onboarding;

/// <summary>Builds one sanitized, project-only export preview from explicitly supplied records.</summary>
public static class OnboardingPackageBuilder
{
    public static OnboardingExportPreview Build(
        SoftwareProject project,
        IReadOnlyList<Milestone> milestones,
        IReadOnlyList<ProjectTask> tasks,
        IReadOnlyList<TaskDependency> dependencies,
        IReadOnlyList<KnowledgeEntry> knowledge,
        IReadOnlyList<TechnicalDecision> decisions,
        IReadOnlyList<EvidenceReference> evidence,
        DateTimeOffset exportedAtUtc,
        IReadOnlyList<OnboardingKnowledgeTag>? knowledgeTags = null,
        ProjectDevelopmentPhaseState? developmentPhase = null)
    {
        ArgumentNullException.ThrowIfNull(project);
        ArgumentNullException.ThrowIfNull(milestones);
        ArgumentNullException.ThrowIfNull(tasks);
        ArgumentNullException.ThrowIfNull(dependencies);
        ArgumentNullException.ThrowIfNull(knowledge);
        ArgumentNullException.ThrowIfNull(decisions);
        ArgumentNullException.ThrowIfNull(evidence);
        ArgumentNullException.ThrowIfNull(developmentPhase);
        if (exportedAtUtc.Offset != TimeSpan.Zero)
            throw new ArgumentException("Export timestamp must be UTC.", nameof(exportedAtUtc));
        if (developmentPhase.ProjectId != project.Id)
            throw new ArgumentException("Development phase belongs to another project.", nameof(developmentPhase));

        var findings = new List<SecretRiskFinding>();
        string Clean(string value, string source)
        {
            var result = SecretRiskRedactor.Redact(value, source);
            findings.AddRange(result.Findings);
            return result.Value;
        }

        var package = new OnboardingPackage(
            OnboardingPackageValidator.CurrentSchemaVersion,
            exportedAtUtc,
            new OnboardingProject(
                project.Id,
                Clean(project.Name, "Project name"),
                Clean(project.Description, "Project description"),
                project.Lifecycle,
                project.CreatedAtUtc,
                project.UpdatedAtUtc,
                developmentPhase.Phase,
                developmentPhase.UpdatedAtUtc),
            milestones.Select(item => new OnboardingMilestone(
                item.Id,
                item.ProjectId,
                Clean(item.Title, $"Milestone {item.Id} title"),
                Clean(item.Description, $"Milestone {item.Id} description"),
                item.Status,
                item.DueAtUtc,
                item.CreatedAtUtc,
                item.UpdatedAtUtc)).ToArray(),
            tasks.Select(item => new OnboardingTask(
                item.Id,
                item.ProjectId,
                item.MilestoneId,
                Clean(item.Title, $"Task {item.Id} title"),
                Clean(item.Description, $"Task {item.Id} description"),
                item.Status,
                item.Priority,
                item.BlockReason is null ? null : Clean(item.BlockReason, $"Task {item.Id} blocker"),
                item.DueAtUtc,
                item.CreatedAtUtc,
                item.UpdatedAtUtc)).ToArray(),
            dependencies.Select(item => new OnboardingDependency(item.TaskId, item.PrerequisiteId)).ToArray(),
            knowledge.Select(item => new OnboardingKnowledge(
                item.Id,
                item.ProjectId,
                Clean(item.Title, $"Knowledge {item.Id} title"),
                Clean(item.Content, $"Knowledge {item.Id} content"),
                item.CreatedAtUtc,
                item.UpdatedAtUtc)).ToArray(),
            decisions.Select(item => new OnboardingDecision(
                item.Id,
                item.ProjectId,
                Clean(item.Title, $"Decision {item.Id} title"),
                Clean(item.Context, $"Decision {item.Id} context"),
                Clean(item.Rationale, $"Decision {item.Id} rationale"),
                Clean(item.Alternatives, $"Decision {item.Id} alternatives"),
                Clean(item.Consequences, $"Decision {item.Id} consequences"),
                item.Status,
                item.CreatedAtUtc,
                item.UpdatedAtUtc)).ToArray(),
            evidence.Select(item => BuildEvidence(item, Clean, findings)).ToArray(),
            (knowledgeTags ?? []).Select(item => new OnboardingKnowledgeTag(
                item.KnowledgeId,
                new KnowledgeTag(item.Name).Name)).ToArray());

        var remainingRisks = OnboardingPackageValidator.Validate(package);
        if (remainingRisks.Count > 0)
            throw new InvalidOperationException("Sanitized onboarding package still contains a recognized secret risk.");
        return new OnboardingExportPreview(package, findings.AsReadOnly());
    }

    private static OnboardingEvidence BuildEvidence(
        EvidenceReference evidence,
        Func<string, string, string> clean,
        List<SecretRiskFinding> findings)
    {
        var urlResult = SecretRiskRedactor.Redact(evidence.Url.OriginalString, $"Evidence {evidence.Id} URL");
        if (urlResult.Findings.Count > 0)
        {
            findings.AddRange(urlResult.Findings);
            throw new InvalidOperationException("Evidence URLs containing recognized secret risks cannot be exported.");
        }
        return new OnboardingEvidence(
            evidence.Id,
            evidence.ProjectId,
            evidence.TaskId,
            evidence.Kind,
            clean(evidence.Label, $"Evidence {evidence.Id} label"),
            evidence.Url.OriginalString,
            evidence.CreatedAtUtc);
    }
}
