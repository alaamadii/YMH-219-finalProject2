using Microsoft.Data.Sqlite;
using ProjectBrain.Application.Projects;
using ProjectBrain.Domain.Projects;
using ProjectBrain.Infrastructure.Persistence;
using Xunit;

namespace ProjectBrain.Tests;

public sealed class ProjectDevelopmentPhaseServiceTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 13, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Change_EnforcesTransitionsRevisionsIsolationAndRestart()
    {
        var root = Path.Combine(Path.GetTempPath(), "projectbrain-phase-service-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        var path = Path.Combine(root, "app.db");
        try
        {
            await LocalDatabase.InitializeAsync(path);
            var factory = new ProjectBrainContextFactory(path);
            var repository = new SqliteProjectRepository(factory);
            var first = SoftwareProject.Create("First", now: T0);
            var second = SoftwareProject.Create("Second", now: T0);
            await repository.AddAsync(first);
            await repository.AddAsync(second);
            var service = CreateService(path, T0.AddMinutes(1));

            var initial = await service.GetAsync(first.Id);
            Assert.Equal(ProjectDevelopmentPhase.Unknown, initial.Phase);
            Assert.Equal(1, initial.Revision);
            var invalid = await Assert.ThrowsAsync<InvalidProjectDevelopmentPhaseTransitionException>(
                () => service.ChangeAsync(first.Id, initial.Revision, ProjectDevelopmentPhase.Design));
            Assert.Equal(ProjectDevelopmentPhase.Unknown, invalid.Current);
            Assert.Equal(ProjectDevelopmentPhase.Design, invalid.Next);
            Assert.Equal(initial, await service.GetAsync(first.Id));

            var requirements = await service.ChangeAsync(
                first.Id, initial.Revision, ProjectDevelopmentPhase.Requirements);
            Assert.Equal(2, requirements.Revision);
            Assert.Equal(T0.AddMinutes(1), requirements.UpdatedAtUtc);
            var unchanged = await service.ChangeAsync(
                first.Id, requirements.Revision, ProjectDevelopmentPhase.Requirements);
            Assert.Equal(requirements, unchanged);
            await Assert.ThrowsAsync<ProjectConcurrencyException>(() => service.ChangeAsync(
                first.Id, initial.Revision, ProjectDevelopmentPhase.Design));

            var design = await CreateService(path, T0.AddMinutes(2)).ChangeAsync(
                first.Id, requirements.Revision, ProjectDevelopmentPhase.Design);
            var back = await CreateService(path, T0.AddMinutes(3)).ChangeAsync(
                first.Id, design.Revision, ProjectDevelopmentPhase.Requirements);
            Assert.Equal(ProjectDevelopmentPhase.Requirements, back.Phase);
            Assert.Equal(4, back.Revision);
            Assert.Equal(ProjectDevelopmentPhase.Unknown, (await CreateService(path, T0).GetAsync(second.Id)).Phase);
            Assert.Equal(back, await CreateService(path, T0.AddMinutes(4)).GetAsync(first.Id));
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public async Task Change_RejectsInvalidInputsAndMissingProject()
    {
        var root = Path.Combine(Path.GetTempPath(), "projectbrain-phase-input-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        var path = Path.Combine(root, "app.db");
        try
        {
            await LocalDatabase.InitializeAsync(path);
            var service = CreateService(path, T0);
            await Assert.ThrowsAsync<ArgumentException>(() => service.GetAsync(Guid.Empty));
            await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => service.ChangeAsync(
                Guid.NewGuid(), 0, ProjectDevelopmentPhase.Requirements));
            await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => service.ChangeAsync(
                Guid.NewGuid(), 1, (ProjectDevelopmentPhase)99));
            var missingId = Guid.NewGuid();
            var missing = await Assert.ThrowsAsync<ProjectNotFoundException>(() => service.GetAsync(missingId));
            Assert.Equal(missingId, missing.ProjectId);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            Directory.Delete(root, true);
        }
    }

    private static ProjectDevelopmentPhaseService CreateService(string path, DateTimeOffset now) => new(
        new SqliteProjectDevelopmentPhaseStore(new ProjectBrainContextFactory(path)),
        new FixedTimeProvider(now));

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
