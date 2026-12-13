using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;
using System.Text.Json.Nodes;
using ProjectBrain.Application.Onboarding;
using ProjectBrain.Application.Planning;
using ProjectBrain.Domain.Activity;
using ProjectBrain.Domain.Knowledge;
using ProjectBrain.Domain.Planning;
using ProjectBrain.Domain.Projects;
using ProjectBrain.Infrastructure.Onboarding;
using ProjectBrain.Infrastructure.Persistence;
using Xunit;

namespace ProjectBrain.Tests;

public sealed class OnboardingPackageTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 4, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task ExportReadImport_RedactsSecretsRemapsIdentityAndPreservesIsolation()
    {
        var root = CreateTemporaryDirectory();
        var packagePath = Path.Combine(root, "onboarding.json");
        var targetPath = Path.Combine(root, "target.db");
        try
        {
            var source = CreateSource();
            var sourcePhase = ProjectDevelopmentPhaseState.Create(source.Project.Id, T0);
            sourcePhase.ChangePhase(ProjectDevelopmentPhase.Requirements, T0.AddMinutes(1));
            sourcePhase.ChangePhase(ProjectDevelopmentPhase.Design, T0.AddMinutes(2));
            var preview = OnboardingPackageBuilder.Build(
                source.Project,
                [source.Milestone],
                [source.FirstTask, source.SecondTask],
                [new TaskDependency(source.SecondTask.Id, source.FirstTask.Id)],
                [source.Knowledge],
                [source.Decision],
                [source.Evidence],
                T0.AddHours(1),
                [new OnboardingKnowledgeTag(source.Knowledge.Id, " Architecture ")],
                sourcePhase);
            Assert.True(preview.RequiresReview);
            Assert.Equal(OnboardingPackageValidator.CurrentSchemaVersion, preview.Package.SchemaVersion);
            Assert.DoesNotContain("sk-abcdefghijklmnopqrstuvwx", preview.Package.Knowledge[0].Content, StringComparison.Ordinal);
            Assert.Contains("[REDACTED SECRET RISK]", preview.Package.Knowledge[0].Content, StringComparison.Ordinal);

            var codec = new JsonOnboardingPackageCodec();
            await codec.WriteAsync(preview.Package, packagePath);
            var roundTrip = await codec.ReadAsync(packagePath);
            Assert.Equal(source.Project.Id, roundTrip.Project.Id);
            Assert.Equal(ProjectDevelopmentPhase.Design, roundTrip.Project.DevelopmentPhase);
            Assert.Equal(2, roundTrip.Tasks.Count);
            Assert.Equal("architecture", Assert.Single(roundTrip.KnowledgeTags!).Name);

            await LocalDatabase.InitializeAsync(targetPath);
            var targetFactory = new ProjectBrainContextFactory(targetPath);
            var unrelated = SoftwareProject.Create("Unrelated target project", now: T0);
            await new SqliteProjectRepository(targetFactory).AddAsync(unrelated);
            var result = await new SqliteOnboardingImportService(targetFactory).ImportAsync(roundTrip);

            Assert.Equal(source.Project.Id, result.SourceProjectId);
            Assert.NotEqual(source.Project.Id, result.ImportedProjectId);
            Assert.Equal(1, result.KnowledgeTagCount);
            await using var target = targetFactory.CreateDbContext();
            Assert.Equal(2, await target.Projects.CountAsync());
            Assert.NotNull(await target.Projects.FindAsync(result.ImportedProjectId));
            Assert.NotNull(await target.Projects.FindAsync(unrelated.Id));
            var importedPhase = await target.ProjectDevelopmentPhases.AsNoTracking()
                .SingleAsync(item => item.ProjectId == result.ImportedProjectId);
            Assert.Equal((int)ProjectDevelopmentPhase.Design, importedPhase.Phase);
            Assert.Equal(T0.AddMinutes(2), importedPhase.UpdatedAtUtc);
            Assert.Equal((int)ProjectDevelopmentPhase.Unknown,
                (await target.ProjectDevelopmentPhases.AsNoTracking()
                    .SingleAsync(item => item.ProjectId == unrelated.Id)).Phase);
            var importedTasks = await target.Tasks.AsNoTracking()
                .Where(task => task.ProjectId == result.ImportedProjectId)
                .ToArrayAsync();
            Assert.Equal(2, importedTasks.Length);
            Assert.DoesNotContain(importedTasks, task => task.Id == source.FirstTask.Id || task.Id == source.SecondTask.Id);
            var importedDependency = Assert.Single(await target.TaskDependencies.AsNoTracking()
                .Where(item => item.ProjectId == result.ImportedProjectId)
                .ToArrayAsync());
            Assert.Contains(importedTasks, task => task.Id == importedDependency.TaskId);
            Assert.Contains(importedTasks, task => task.Id == importedDependency.PrerequisiteId);
            var importedEvidence = Assert.Single(await target.Evidence.AsNoTracking()
                .Where(item => item.ProjectId == result.ImportedProjectId)
                .ToArrayAsync());
            Assert.Contains(importedTasks, task => task.Id == importedEvidence.TaskId);
            Assert.Contains("[REDACTED SECRET RISK]", Assert.Single(await target.Knowledge.AsNoTracking()
                .Where(item => item.ProjectId == result.ImportedProjectId)
                .Select(item => item.Content)
                .ToArrayAsync()), StringComparison.Ordinal);
            var importedKnowledge = Assert.Single(await target.Knowledge.AsNoTracking()
                .Where(item => item.ProjectId == result.ImportedProjectId)
                .ToArrayAsync());
            var importedTag = Assert.Single(await target.KnowledgeTags.AsNoTracking()
                .Where(item => item.ProjectId == result.ImportedProjectId)
                .ToArrayAsync());
            Assert.Equal(importedKnowledge.Id, importedTag.KnowledgeId);
            Assert.Equal("architecture", importedTag.Name);
            var importEvent = Assert.Single(await target.ActivityEvents.AsNoTracking()
                .Where(item => item.ProjectId == result.ImportedProjectId)
                .ToArrayAsync());
            Assert.Equal((int)ActivityKind.Imported, importEvent.Kind);
            Assert.Equal((int)ActivityOrigin.Import, importEvent.Origin);
        }
        finally
        {
            Cleanup(root);
        }
    }

    [Fact]
    public async Task CodecAndImporter_AcceptSafeV1WithoutKnowledgeTags()
    {
        var root = CreateTemporaryDirectory();
        var path = Path.Combine(root, "legacy-v1.json");
        var targetPath = Path.Combine(root, "target.db");
        try
        {
            var source = CreateSource();
            var current = OnboardingPackageBuilder.Build(
                source.Project, [source.Milestone], [source.FirstTask, source.SecondTask],
                [new TaskDependency(source.SecondTask.Id, source.FirstTask.Id)], [source.Knowledge],
                [source.Decision], [source.Evidence], T0.AddHours(1),
                developmentPhase: ProjectDevelopmentPhaseState.Create(source.Project.Id, T0)).Package;
            var legacy = current with { SchemaVersion = 1, KnowledgeTags = null };
            var legacyJson = JsonSerializer.Serialize(legacy);
            var invalidLegacyPath = Path.Combine(root, "legacy-v1-with-v2-field.json");
            await File.WriteAllTextAsync(invalidLegacyPath, legacyJson);
            var codec = new JsonOnboardingPackageCodec();
            await Assert.ThrowsAsync<InvalidDataException>(() => codec.ReadAsync(invalidLegacyPath));
            await Assert.ThrowsAsync<InvalidDataException>(() => codec.WriteAsync(
                legacy, Path.Combine(root, "legacy-write.json")));

            var document = JsonNode.Parse(legacyJson)!.AsObject();
            Assert.True(document.Remove(nameof(OnboardingPackage.KnowledgeTags)));
            var legacyProject = document[nameof(OnboardingPackage.Project)]!.AsObject();
            Assert.True(legacyProject.Remove(nameof(OnboardingProject.DevelopmentPhase)));
            Assert.True(legacyProject.Remove(nameof(OnboardingProject.DevelopmentPhaseUpdatedAtUtc)));
            await File.WriteAllTextAsync(path, document.ToJsonString());

            var read = await codec.ReadAsync(path);
            Assert.Equal(1, read.SchemaVersion);
            Assert.Null(read.KnowledgeTags);
            await LocalDatabase.InitializeAsync(targetPath);
            var factory = new ProjectBrainContextFactory(targetPath);
            var result = await new SqliteOnboardingImportService(factory).ImportAsync(read);
            Assert.Equal(0, result.KnowledgeTagCount);
            await using var db = factory.CreateDbContext();
            Assert.Single(await db.Projects.ToListAsync());
            Assert.Empty(await db.KnowledgeTags.ToListAsync());
            Assert.Equal((int)ProjectDevelopmentPhase.Unknown,
                (await db.ProjectDevelopmentPhases.SingleAsync()).Phase);
        }
        finally
        {
            Cleanup(root);
        }
    }

    [Fact]
    public async Task Codec_RejectsOverwriteUnknownFieldsAndOversizedInput()
    {
        var root = CreateTemporaryDirectory();
        var path = Path.Combine(root, "package.json");
        try
        {
            var source = CreateSource();
            var package = OnboardingPackageBuilder.Build(
                source.Project, [source.Milestone], [source.FirstTask, source.SecondTask],
                [new TaskDependency(source.SecondTask.Id, source.FirstTask.Id)], [source.Knowledge],
                [source.Decision], [source.Evidence], T0.AddHours(1),
                developmentPhase: ProjectDevelopmentPhaseState.Create(source.Project.Id, T0)).Package;
            var codec = new JsonOnboardingPackageCodec();
            await codec.WriteAsync(package, path);
            await Assert.ThrowsAsync<IOException>(() => codec.WriteAsync(package, path));

            var json = await File.ReadAllTextAsync(path);
            var unknownPath = Path.Combine(root, "unknown.json");
            await File.WriteAllTextAsync(unknownPath, json.Replace(
                "{",
                "{\"Unexpected\":true,",
                StringComparison.Ordinal));
            await Assert.ThrowsAsync<JsonException>(() => codec.ReadAsync(unknownPath));

            var oversizedPath = Path.Combine(root, "oversized.json");
            await File.WriteAllBytesAsync(
                oversizedPath,
                new byte[JsonOnboardingPackageCodec.MaximumPackageBytes + 1]);
            await Assert.ThrowsAsync<InvalidDataException>(() => codec.ReadAsync(oversizedPath));
        }
        finally
        {
            Cleanup(root);
        }
    }

    [Fact]
    public async Task Import_RejectsCrossProjectLinksAndUnredactedSecretsBeforeWriting()
    {
        var root = CreateTemporaryDirectory();
        var targetPath = Path.Combine(root, "target.db");
        try
        {
            var source = CreateSource();
            var package = OnboardingPackageBuilder.Build(
                source.Project, [source.Milestone], [source.FirstTask, source.SecondTask],
                [new TaskDependency(source.SecondTask.Id, source.FirstTask.Id)], [source.Knowledge],
                [source.Decision], [source.Evidence], T0.AddHours(1),
                developmentPhase: ProjectDevelopmentPhaseState.Create(source.Project.Id, T0)).Package;
            await LocalDatabase.InitializeAsync(targetPath);
            var factory = new ProjectBrainContextFactory(targetPath);
            var importer = new SqliteOnboardingImportService(factory);

            var unredacted = package with
            {
                Knowledge = [package.Knowledge[0] with { Content = "token=abcdefghijklmnopqrstuv" }]
            };
            await Assert.ThrowsAsync<InvalidDataException>(() => importer.ImportAsync(unredacted));

            var crossProject = package with
            {
                Tasks = [package.Tasks[0] with { ProjectId = Guid.NewGuid() }, package.Tasks[1]]
            };
            await Assert.ThrowsAnyAsync<Exception>(() => importer.ImportAsync(crossProject));

            var missingV2Tags = package with { KnowledgeTags = null };
            await Assert.ThrowsAsync<InvalidDataException>(() => importer.ImportAsync(missingV2Tags));
            var outsideKnowledge = package with
            {
                KnowledgeTags = [new OnboardingKnowledgeTag(Guid.NewGuid(), "architecture")]
            };
            await Assert.ThrowsAsync<InvalidDataException>(() => importer.ImportAsync(outsideKnowledge));
            var duplicateTags = package with
            {
                KnowledgeTags =
                [
                    new OnboardingKnowledgeTag(source.Knowledge.Id, "architecture"),
                    new OnboardingKnowledgeTag(source.Knowledge.Id, "architecture")
                ]
            };
            await Assert.ThrowsAsync<InvalidDataException>(() => importer.ImportAsync(duplicateTags));
            var v1WithTags = package with { SchemaVersion = 1 };
            await Assert.ThrowsAsync<InvalidDataException>(() => importer.ImportAsync(v1WithTags));
            await using var db = factory.CreateDbContext();
            Assert.Empty(await db.Projects.ToListAsync());
        }
        finally
        {
            Cleanup(root);
        }
    }

    [Fact]
    public void ProjectBrief_UsesRecordedStateAndKeepsCompletedDistinctFromVerified()
    {
        var source = CreateSource();
        var preview = OnboardingPackageBuilder.Build(
            source.Project, [source.Milestone], [source.FirstTask, source.SecondTask],
            [new TaskDependency(source.SecondTask.Id, source.FirstTask.Id)], [source.Knowledge],
            [source.Decision], [source.Evidence], T0.AddHours(1),
            developmentPhase: ProjectDevelopmentPhaseState.Create(source.Project.Id, T0));
        var actions = NextActionPlanner.Plan(
            source.Project.Id,
            [Snapshot(source.FirstTask), Snapshot(source.SecondTask)],
            [new TaskDependency(source.SecondTask.Id, source.FirstTask.Id)]);

        var brief = ProjectBriefGenerator.Generate(
            preview.Package,
            actions,
            "Run dotnet restore, build, and test.");

        Assert.Contains("Completed: 1", brief.Content, StringComparison.Ordinal);
        Assert.Contains("Development phase: Unknown", brief.Content, StringComparison.Ordinal);
        Assert.Contains("Verified: 0", brief.Content, StringComparison.Ordinal);
        Assert.Contains("Storage (Accepted)", brief.Content, StringComparison.Ordinal);
        Assert.Contains("UI [StartTask]", brief.Content, StringComparison.Ordinal);
        Assert.Contains("not independent proof", brief.Content, StringComparison.Ordinal);
    }

    [Fact]
    public void PhaseExport_RejectsCrossProjectStateAndMalformedPhase()
    {
        var source = CreateSource();
        Assert.Throws<ArgumentNullException>(() => OnboardingPackageBuilder.Build(
            source.Project, [], [], [], [], [], [], T0.AddHours(1)));
        var foreignPhase = ProjectDevelopmentPhaseState.Create(Guid.NewGuid(), T0);
        Assert.Throws<ArgumentException>(() => OnboardingPackageBuilder.Build(
            source.Project, [], [], [], [], [], [], T0.AddHours(1),
            developmentPhase: foreignPhase));

        var package = OnboardingPackageBuilder.Build(
            source.Project, [], [], [], [], [], [], T0.AddHours(1),
            developmentPhase: ProjectDevelopmentPhaseState.Create(source.Project.Id, T0)).Package;
        Assert.Throws<InvalidDataException>(() => OnboardingPackageValidator.Validate(package with
        {
            Project = package.Project with { DevelopmentPhase = (ProjectDevelopmentPhase)99 }
        }));
        Assert.Throws<InvalidDataException>(() => OnboardingPackageValidator.Validate(package with
        {
            Project = package.Project with { DevelopmentPhaseUpdatedAtUtc = T0.AddHours(2) }
        }));
    }

    private static SourceData CreateSource()
    {
        var project = SoftwareProject.Create("Exported project", "Only this project", T0);
        project.ChangeLifecycle(ProjectLifecycle.Active, T0);
        var milestone = Milestone.Create(project.Id, "MVP", "First release", now: T0);
        var firstTask = ProjectTask.Create(project.Id, "Foundation", "Build core", now: T0);
        firstTask.AssignMilestone(milestone, T0);
        firstTask.ChangeStatus(ProjectBrain.Domain.Planning.TaskStatus.InProgress, now: T0);
        firstTask.ChangeStatus(ProjectBrain.Domain.Planning.TaskStatus.Completed, now: T0);
        var secondTask = ProjectTask.Create(project.Id, "UI", "Build UI", TaskPriority.High, T0);
        secondTask.AssignMilestone(milestone, T0);
        var knowledge = KnowledgeEntry.Create(
            project.Id,
            "Setup",
            "Use .NET 10; api_key=sk-abcdefghijklmnopqrstuvwx",
            T0);
        var decision = TechnicalDecision.Create(
            project.Id,
            "Storage",
            "Offline requirement",
            "Use SQLite",
            now: T0);
        decision.ChangeStatus(DecisionStatus.Accepted, T0);
        var evidence = EvidenceReference.Create(
            project.Id,
            EvidenceKind.Document,
            "Architecture document",
            "https://example.com/architecture",
            firstTask.Id,
            T0);
        return new SourceData(project, milestone, firstTask, secondTask, knowledge, decision, evidence);
    }

    private static TaskSnapshot Snapshot(ProjectTask task) => new(
        task.Id,
        task.ProjectId,
        task.MilestoneId,
        task.Title,
        task.Description,
        task.Status,
        task.Priority,
        task.BlockReason,
        task.DueAtUtc,
        task.CreatedAtUtc,
        task.UpdatedAtUtc,
        1);

    private static string CreateTemporaryDirectory()
    {
        var root = Path.Combine(Path.GetTempPath(), "projectbrain-onboarding-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        return root;
    }

    private static void Cleanup(string root)
    {
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(root)) Directory.Delete(root, true);
    }

    private sealed record SourceData(
        SoftwareProject Project,
        Milestone Milestone,
        ProjectTask FirstTask,
        ProjectTask SecondTask,
        KnowledgeEntry Knowledge,
        TechnicalDecision Decision,
        EvidenceReference Evidence);
}
