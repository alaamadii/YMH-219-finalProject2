using ProjectBrain.Application.Knowledge;
using ProjectBrain.Application.Projects;
using ProjectBrain.Domain.Planning;
using ProjectBrain.Domain.Projects;
using ProjectBrain.Infrastructure.Persistence;
using Xunit;

namespace ProjectBrain.Tests;

public sealed class MemoryCenterTests
{
    [Fact]
    public async Task MemoryLinksFiltersEditsAndRestorationAreProjectScoped()
    {
        using var db = await WorkspaceApplicationServiceTests.TestDatabase.CreateAsync();
        var projects = new SqliteProjectRepository(db.Factory);
        var project = SoftwareProject.Create("Manual");
        var other = SoftwareProject.Create("Other");
        await projects.AddAsync(project);
        await projects.AddAsync(other);
        var id = project.Id;
        var task = ProjectTask.Create(id, "Test");
        var milestone = Milestone.Create(id, "Ship");
        await new SqliteTaskStore(db.Factory).AddAsync(task);
        await new SqliteMilestoneStore(db.Factory).AddAsync(milestone);
        KnowledgeWorkspaceService Open() => new(new SqliteKnowledgeEntryStore(db.Factory),
            new SqliteTechnicalDecisionStore(db.Factory), new SqliteEvidenceStore(db.Factory),
            new SqliteKnowledgeTagStore(db.Factory));
        var service = Open();
        var draft = new MemoryDraft("Broken", "Login failed",
            new(MemoryCategory.Problem, MemoryImportance.Critical, true, task.Id, milestone.Id, Tags: "Auth, UI"));
        var problemId = await service.SaveMemoryAsync(id, draft);
        var solutionId = await service.SaveMemoryAsync(id, new("Fix", "Restore session", new(MemoryCategory.Solution)));
        var filter = new MemoryFilter("login", MemoryCategory.Problem, MemoryImportance.Critical, "AUTH", task.Id, true);
        var original = Assert.Single(await Open().MemoriesAsync(id, filter));
        Assert.Equal(problemId, original.Id);
        Assert.Equal(milestone.Id, original.Value.Metadata.MilestoneId);
        Assert.Equal(problemId, (await service.MemoriesAsync(id))[0].Id);
        Assert.Single(await service.SearchKnowledgeByTagAsync(id, "auth"));
        Assert.Empty(await service.MemoriesAsync(other.Id));
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.SaveMemoryAsync(other.Id, draft));
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.SaveMemoryAsync(other.Id,
            draft with { Metadata = new(MemoryCategory.Problem, SolutionId: solutionId) }));
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.SaveMemoryAsync(id,
            draft with { Metadata = new(MemoryCategory.Problem, SolutionId: problemId) }, original));
        var edited = draft with
        {
            Title = "Login",
            Metadata = draft.Metadata with
            { SolutionId = solutionId, Resolved = true, Tags = "auth, sessions" }
        };
        await service.SaveMemoryAsync(id, edited, original);
        Assert.Empty(await Open().MemoriesAsync(id, filter));
        Assert.Empty(await service.SearchKnowledgeByTagAsync(id, "ui"));
        await Assert.ThrowsAsync<KnowledgeEntryConcurrencyException>(() => service.SaveMemoryAsync(id, draft, original));
        var archive = new SqliteProjectContentArchiveStore(db.Factory);
        await archive.SetArchivedAsync(id, ProjectContentType.Knowledge, solutionId, true, DateTimeOffset.UtcNow);
        Assert.Single(await service.MemoriesAsync(id, filter));
        await archive.SetArchivedAsync(id, ProjectContentType.Knowledge, solutionId, false, DateTimeOffset.UtcNow);
        var saved = (await Open().MemoriesAsync(id))[0];
        Assert.Equal(edited, saved.Value);
        Assert.Equal(original.CreatedAtUtc, saved.CreatedAtUtc);
        Assert.True(saved.UpdatedAtUtc >= original.UpdatedAtUtc);
    }

    [Fact]
    public async Task DecisionsUseExistingRecordsAndRespectStaleWrites()
    {
        using var db = await WorkspaceApplicationServiceTests.TestDatabase.CreateAsync();
        var project = SoftwareProject.Create("Offline");
        await new SqliteProjectRepository(db.Factory).AddAsync(project);
        var service = new KnowledgeWorkspaceService(new SqliteKnowledgeEntryStore(db.Factory),
            new SqliteTechnicalDecisionStore(db.Factory), new SqliteEvidenceStore(db.Factory),
            new SqliteKnowledgeTagStore(db.Factory));
        var id = project.Id;
        var draft = new MemoryDraft("Storage", "Single user", new(MemoryCategory.Decision, Tags: "db"),
            "Offline", "Local backups", "Server");
        var key = await service.SaveMemoryAsync(id, draft);
        var item = Assert.Single(await service.MemoriesAsync(id, new(Tag: "db")));
        Assert.Equal(draft, item.Value);
        Assert.Empty(await service.RecentAsync(id, 10));
        await service.SaveMemoryAsync(id, draft with { Consequences = "Back up daily" }, item);
        Assert.Equal("Back up daily", (await service.GetDecisionAsync(id, key)).Consequences);
        await Assert.ThrowsAsync<KnowledgeEntryConcurrencyException>(() => service.SaveMemoryAsync(id, draft, item));
        await Assert.ThrowsAsync<ArgumentException>(() => service.SaveMemoryAsync(id, draft with { Rationale = "" }));
    }
}
