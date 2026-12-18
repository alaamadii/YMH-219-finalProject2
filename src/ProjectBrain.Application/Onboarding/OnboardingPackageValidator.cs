using ProjectBrain.Application.Prompts;
using ProjectBrain.Domain.Knowledge;
using ProjectBrain.Domain.Planning;
using ProjectBrain.Domain.Projects;

namespace ProjectBrain.Application.Onboarding;

public static class OnboardingPackageValidator
{
    public const int MinimumSupportedSchemaVersion = 1;
    public const int CurrentSchemaVersion = 3;
    public const int MaximumRecordsPerSection = 5_000;

    public static IReadOnlyList<SecretRiskFinding> Validate(OnboardingPackage package)
    {
        ArgumentNullException.ThrowIfNull(package);
        if (package.SchemaVersion is < MinimumSupportedSchemaVersion or > CurrentSchemaVersion)
            throw new InvalidDataException($"Unsupported onboarding schema version {package.SchemaVersion}.");
        if (package.ExportedAtUtc.Offset != TimeSpan.Zero)
            throw new InvalidDataException("Export timestamp must be UTC.");
        ArgumentNullException.ThrowIfNull(package.Project);
        RequireCollections(package);
        CheckCount(package.Milestones, nameof(package.Milestones));
        CheckCount(package.Tasks, nameof(package.Tasks));
        CheckCount(package.Dependencies, nameof(package.Dependencies));
        CheckCount(package.Knowledge, nameof(package.Knowledge));
        CheckCount(package.Decisions, nameof(package.Decisions));
        CheckCount(package.Evidence, nameof(package.Evidence));
        if (package.SchemaVersion >= 2 && package.KnowledgeTags is null)
            throw new InvalidDataException("Schema v2 and later require a KnowledgeTags section.");
        if (package.SchemaVersion == MinimumSupportedSchemaVersion && package.KnowledgeTags is not null)
            throw new InvalidDataException("Schema v1 does not define a KnowledgeTags section.");
        if (package.KnowledgeTags is not null)
            CheckCount(package.KnowledgeTags, nameof(package.KnowledgeTags));

        _ = SoftwareProject.Rehydrate(
            package.Project.Id,
            package.Project.Name,
            package.Project.Description,
            package.Project.Lifecycle,
            package.Project.CreatedAtUtc,
            package.Project.UpdatedAtUtc);
        if (package.SchemaVersion == CurrentSchemaVersion)
        {
            if (!package.Project.DevelopmentPhase.HasValue ||
                !package.Project.DevelopmentPhaseUpdatedAtUtc.HasValue)
                throw new InvalidDataException("Schema v3 requires development phase state.");
            try
            {
                _ = ProjectDevelopmentPhaseState.Rehydrate(
                    package.Project.Id,
                    package.Project.DevelopmentPhase.Value,
                    package.Project.DevelopmentPhaseUpdatedAtUtc.Value);
            }
            catch (ArgumentException exception)
            {
                throw new InvalidDataException("Package contains invalid development phase state.", exception);
            }
            if (package.Project.DevelopmentPhaseUpdatedAtUtc < package.Project.CreatedAtUtc)
                throw new InvalidDataException("Development phase timestamp cannot precede project creation.");
            if (package.Project.DevelopmentPhaseUpdatedAtUtc > package.ExportedAtUtc)
                throw new InvalidDataException("Development phase timestamp cannot follow export time.");
        }
        else if (package.Project.DevelopmentPhase.HasValue ||
                 package.Project.DevelopmentPhaseUpdatedAtUtc.HasValue)
            throw new InvalidDataException("Legacy schemas cannot include development phase state.");

        EnsureUnique(package.Milestones.Select(item => item.Id), "milestone");
        EnsureUnique(package.Tasks.Select(item => item.Id), "task");
        EnsureUnique(package.Knowledge.Select(item => item.Id), "knowledge");
        EnsureUnique(package.Decisions.Select(item => item.Id), "decision");
        EnsureUnique(package.Evidence.Select(item => item.Id), "evidence");

        var milestones = package.Milestones.Select(item => Milestone.Rehydrate(
            item.Id, item.ProjectId, item.Title, item.Description, item.Status,
            item.DueAtUtc, item.CreatedAtUtc, item.UpdatedAtUtc)).ToArray();
        var milestoneIds = milestones.Select(item => item.Id).ToHashSet();
        var tasks = package.Tasks.Select(item => ProjectTask.Rehydrate(
            item.Id, item.ProjectId, item.MilestoneId, item.Title, item.Description,
            item.Status, item.Priority, item.BlockReason, item.DueAtUtc,
            item.CreatedAtUtc, item.UpdatedAtUtc)).ToArray();
        var taskIds = tasks.Select(item => item.Id).ToHashSet();

        EnsureProjectOwnership(package.Project.Id, milestones.Select(item => item.ProjectId), "milestone");
        EnsureProjectOwnership(package.Project.Id, tasks.Select(item => item.ProjectId), "task");
        if (tasks.Any(task => task.MilestoneId.HasValue && !milestoneIds.Contains(task.MilestoneId.Value)))
            throw new InvalidDataException("A task references a milestone outside this package.");
        _ = new ProjectTaskGraph(
            package.Project.Id,
            tasks,
            package.Dependencies.Select(item => (item.TaskId, item.PrerequisiteId)));

        var knowledge = package.Knowledge.Select(item => KnowledgeEntry.Rehydrate(
            item.Id, item.ProjectId, item.Title, item.Content,
            item.CreatedAtUtc, item.UpdatedAtUtc)).ToArray();
        EnsureProjectOwnership(package.Project.Id, knowledge.Select(item => item.ProjectId), "knowledge");
        ValidateKnowledgeTags(package.KnowledgeTags ?? [], knowledge.Select(item => item.Id).ToHashSet());
        var decisions = package.Decisions.Select(item => TechnicalDecision.Rehydrate(
            item.Id, item.ProjectId, item.Title, item.Context, item.Rationale,
            item.Alternatives, item.Consequences, item.Status,
            item.CreatedAtUtc, item.UpdatedAtUtc)).ToArray();
        EnsureProjectOwnership(package.Project.Id, decisions.Select(item => item.ProjectId), "decision");
        var evidence = package.Evidence.Select(item => EvidenceReference.Rehydrate(
            item.Id, item.ProjectId, item.Kind, item.Label, item.Url,
            item.TaskId, item.CreatedAtUtc)).ToArray();
        EnsureProjectOwnership(package.Project.Id, evidence.Select(item => item.ProjectId), "evidence");
        if (evidence.Any(item => item.TaskId.HasValue && !taskIds.Contains(item.TaskId.Value)))
            throw new InvalidDataException("Evidence references a task outside this package.");

        return FindSecretRisks(package);
    }

    private static System.Collections.ObjectModel.ReadOnlyCollection<SecretRiskFinding> FindSecretRisks(
        OnboardingPackage package)
    {
        var findings = new List<SecretRiskFinding>();
        AddRisk(package.Project.Name, "Project name", findings);
        AddRisk(package.Project.Description, "Project description", findings);
        foreach (var item in package.Milestones)
        {
            AddRisk(item.Title, $"Milestone {item.Id} title", findings);
            AddRisk(item.Description, $"Milestone {item.Id} description", findings);
        }
        foreach (var item in package.Tasks)
        {
            AddRisk(item.Title, $"Task {item.Id} title", findings);
            AddRisk(item.Description, $"Task {item.Id} description", findings);
            AddRisk(item.BlockReason ?? string.Empty, $"Task {item.Id} blocker", findings);
        }
        foreach (var item in package.Knowledge)
        {
            AddRisk(item.Title, $"Knowledge {item.Id} title", findings);
            AddRisk(item.Content, $"Knowledge {item.Id} content", findings);
        }
        foreach (var item in package.Decisions)
        {
            AddRisk(item.Title, $"Decision {item.Id} title", findings);
            AddRisk(item.Context, $"Decision {item.Id} context", findings);
            AddRisk(item.Rationale, $"Decision {item.Id} rationale", findings);
            AddRisk(item.Alternatives, $"Decision {item.Id} alternatives", findings);
            AddRisk(item.Consequences, $"Decision {item.Id} consequences", findings);
        }
        foreach (var item in package.Evidence)
        {
            AddRisk(item.Label, $"Evidence {item.Id} label", findings);
            AddRisk(item.Url, $"Evidence {item.Id} URL", findings);
        }
        return findings.AsReadOnly();
    }

    private static void AddRisk(string text, string source, List<SecretRiskFinding> findings)
        => findings.AddRange(SecretRiskRedactor.Redact(text, source).Findings);

    private static void RequireCollections(OnboardingPackage package)
    {
        ArgumentNullException.ThrowIfNull(package.Milestones);
        ArgumentNullException.ThrowIfNull(package.Tasks);
        ArgumentNullException.ThrowIfNull(package.Dependencies);
        ArgumentNullException.ThrowIfNull(package.Knowledge);
        ArgumentNullException.ThrowIfNull(package.Decisions);
        ArgumentNullException.ThrowIfNull(package.Evidence);
    }

    private static void CheckCount<T>(IReadOnlyCollection<T> items, string section)
    {
        if (items.Count > MaximumRecordsPerSection)
            throw new InvalidDataException($"The {section} section exceeds {MaximumRecordsPerSection} records.");
    }

    private static void EnsureUnique(IEnumerable<Guid> ids, string recordType)
    {
        var values = ids.ToArray();
        if (values.Any(id => id == Guid.Empty) || values.Distinct().Count() != values.Length)
            throw new InvalidDataException($"Package contains invalid or duplicate {recordType} IDs.");
    }

    private static void EnsureProjectOwnership(Guid projectId, IEnumerable<Guid> projectIds, string recordType)
    {
        if (projectIds.Any(id => id != projectId))
            throw new InvalidDataException($"Package contains a cross-project {recordType} record.");
    }

    private static void ValidateKnowledgeTags(
        IReadOnlyList<OnboardingKnowledgeTag> tags,
        HashSet<Guid> knowledgeIds)
    {
        var keys = new HashSet<(Guid KnowledgeId, string Name)>();
        foreach (var item in tags)
        {
            if (item is null)
                throw new InvalidDataException("KnowledgeTags cannot contain null records.");
            if (!knowledgeIds.Contains(item.KnowledgeId))
                throw new InvalidDataException("A knowledge tag references an entry outside this package.");
            KnowledgeTag tag;
            try
            {
                tag = new KnowledgeTag(item.Name);
            }
            catch (Exception exception) when (exception is ArgumentException or ArgumentNullException)
            {
                throw new InvalidDataException("Package contains an invalid knowledge tag.", exception);
            }
            if (!string.Equals(item.Name, tag.Name, StringComparison.Ordinal))
                throw new InvalidDataException("Knowledge tags must use their normalized lowercase form.");
            if (!keys.Add((item.KnowledgeId, tag.Name)))
                throw new InvalidDataException("Package contains a duplicate knowledge tag.");
        }
    }
}
