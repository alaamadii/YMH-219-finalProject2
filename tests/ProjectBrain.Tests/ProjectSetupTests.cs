using Microsoft.Data.Sqlite;
using ProjectBrain.Application.Projects;
using ProjectBrain.Domain.Projects;
using ProjectBrain.Infrastructure.Persistence;
using Xunit;

namespace ProjectBrain.Tests;

public sealed class ProjectSetupTests
{
    [Fact]
    public void OnlyNameIsRequiredAndDatesMustBeOrdered()
    {
        var minimal = new ProjectSetup("Local", "", ProjectDevelopmentPhase.Unknown, new());
        minimal.Validate();
        Assert.Throws<ArgumentException>(() => (minimal with { Name = "   " }).Validate());
        Assert.Throws<ArgumentException>(() => (minimal with { Name = new string('x', 121) }).Validate());
        Assert.Throws<ArgumentException>(() => (minimal with { Description = new string('x', 2001) }).Validate());
        var date = new DateOnly(2026, 12, 21);
        (minimal with { Details = new(Deadline: date) }).Validate();
        Assert.Throws<ArgumentException>(() => (minimal with { Details = new(StartDate: date, Deadline: date.AddDays(-1)) }).Validate());
    }

    [Fact]
    public async Task SetupRoundTripsAllFieldsAndRejectsConflictingEditsAtomically()
    {
        var root = Directory.CreateTempSubdirectory();
        try
        {
            var path = Path.Combine(root.FullName, "setup.db");
            await LocalDatabase.InitializeAsync(path);
            var factory = new ProjectBrainContextFactory(path);
            var store = new SqliteProjectRepository(factory);
            var details = new ProjectDetails("Objectives", "Desktop", new(2026, 10, 1), new(2027, 1, 1),
                "C#", ".NET", "SQLite", "Layers", "VS", "متطلبات\nOffline", "Export", "Create",
                "Latency", "Local only", "Tests", "Review", "Release");
            var value = new ProjectSetup("Alpha", "First", ProjectDevelopmentPhase.Design, details);
            var id = await store.SaveSetupAsync(value);
            var other = SoftwareProject.Create("Beta");
            await store.AddAsync(other);
            var reopened = new SqliteProjectRepository(new ProjectBrainContextFactory(path));
            var original = await reopened.LoadSetupAsync(id);
            Assert.Equal(value, original.Value);
            var edit = value with
            {
                Name = "Updated",
                Phase = ProjectDevelopmentPhase.Implementation,
                Details = details with { Deadline = null, Tools = "CLI" }
            };
            await reopened.SaveSetupAsync(edit, original);
            await Assert.ThrowsAsync<ProjectConcurrencyException>(() => store.SaveSetupAsync(value, original));
            var current = await store.LoadSetupAsync(id);
            Assert.Equal(edit, current.Value);
            Assert.Equal(original.PhaseRevision + 1, current.PhaseRevision);
            await Assert.ThrowsAsync<InvalidOperationException>(() => store.SaveSetupAsync(
                value with { Phase = ProjectDevelopmentPhase.Unknown }, current));
            Assert.Equal(current, await reopened.LoadSetupAsync(id));
            Assert.Equal(new ProjectDetails(), (await store.LoadSetupAsync(other.Id)).Value.Details);
            Assert.Equal("Beta", (await store.LoadSetupAsync(other.Id)).Value.Name);
        }
        finally { SqliteConnection.ClearAllPools(); root.Delete(true); }
    }
}
