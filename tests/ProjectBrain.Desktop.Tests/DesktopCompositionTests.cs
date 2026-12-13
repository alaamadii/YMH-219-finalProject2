using Microsoft.Data.Sqlite;
using ProjectBrain.Desktop;
using ProjectBrain.Domain.Planning;
using ProjectBrain.Domain.Projects;
using Xunit;

namespace ProjectBrain.Desktop.Tests;

public sealed class DesktopCompositionTests
{
    [Fact]
    public async Task CreateAsync_InitializesSQLiteAndWiresProjectScopedServicesAcrossRestart()
    {
        var root = CreateTestDirectory();
        var path = Path.Combine(root, "workspace.db");
        try
        {
            Guid firstId;
            Guid secondId;
            Guid taskId;
            using (var desktop = await DesktopServices.CreateAsync(path))
            {
                Assert.Equal(path, desktop.DatabasePath);
                var first = await desktop.Projects.CreateAsync("First project");
                var second = await desktop.Projects.CreateAsync("Second project");
                firstId = first.Id;
                secondId = second.Id;
                var milestone = await desktop.Planning.CreateMilestoneAsync(firstId, "First release");
                var task = await desktop.Planning.CreateTaskAsync(
                    firstId, "Prepare release", priority: TaskPriority.High, milestoneId: milestone.Id);
                taskId = task.Id;
                await desktop.Knowledge.CreateKnowledgeAsync(firstId, "Release note", "Project-specific context");

                var firstDashboard = await desktop.Dashboard.GetAsync(firstId);
                var secondDashboard = await desktop.Dashboard.GetAsync(secondId);
                Assert.Equal("First project", firstDashboard.Project.Name);
                Assert.Equal(1, firstDashboard.Milestones.Total);
                Assert.Equal(0, secondDashboard.Milestones.Total);
                Assert.Empty(await desktop.Planning.ListTasksAsync(secondId));
                Assert.Empty(await desktop.Knowledge.SearchKnowledgeAsync(secondId, "Release"));
            }

            using (var reopened = await DesktopServices.CreateAsync(path))
            {
                Assert.Equal(2, (await reopened.Projects.SearchAsync(null)).Count);
                Assert.Equal(taskId, Assert.Single(await reopened.Planning.ListTasksAsync(firstId)).Id);
                Assert.Empty(await reopened.Planning.ListTasksAsync(secondId));
                Assert.Single(await reopened.Knowledge.SearchKnowledgeAsync(firstId, "Release"));
                Assert.Empty(await reopened.Knowledge.SearchKnowledgeAsync(secondId, "Release"));
            }
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task BuildExportAsync_ExportsOnlySelectedProjectAndImportCreatesIndependentIdentity()
    {
        var root = CreateTestDirectory();
        var path = Path.Combine(root, "workspace.db");
        try
        {
            using var desktop = await DesktopServices.CreateAsync(path);
            var selected = await desktop.Projects.CreateAsync("Selected project");
            var other = await desktop.Projects.CreateAsync("Other project");
            var phase = await desktop.Phases.GetAsync(selected.Id);
            await desktop.Phases.ChangeAsync(selected.Id, phase.Revision, ProjectDevelopmentPhase.Requirements);
            await desktop.Planning.CreateTaskAsync(selected.Id, "Selected task");
            await desktop.Planning.CreateTaskAsync(other.Id, "Other task");
            var knowledge = await desktop.Knowledge.CreateKnowledgeAsync(selected.Id, "Design note", "Local content");
            await desktop.Knowledge.ReplaceKnowledgeTagsAsync(selected.Id, knowledge.Id, ["architecture"]);

            var preview = await desktop.BuildExportAsync(selected.Id);

            Assert.False(preview.RequiresReview);
            Assert.Equal(selected.Id, preview.Package.Project.Id);
            Assert.Equal(ProjectDevelopmentPhase.Requirements, preview.Package.Project.DevelopmentPhase);
            Assert.Equal("Selected task", Assert.Single(preview.Package.Tasks).Title);
            Assert.DoesNotContain(preview.Package.Tasks, item => item.Title == "Other task");
            Assert.Equal("architecture", Assert.Single(preview.Package.KnowledgeTags!).Name);

            var imported = await desktop.OnboardingImport.ImportAsync(preview.Package);
            Assert.Equal(selected.Id, imported.SourceProjectId);
            Assert.NotEqual(selected.Id, imported.ImportedProjectId);
            Assert.NotEqual(other.Id, imported.ImportedProjectId);
            Assert.Equal(1, imported.TaskCount);
            Assert.Equal(ProjectDevelopmentPhase.Requirements,
                (await desktop.Phases.GetAsync(imported.ImportedProjectId)).Phase);
            Assert.Equal("Selected task",
                Assert.Single(await desktop.Planning.ListTasksAsync(imported.ImportedProjectId)).Title);
            Assert.Equal("Other task", Assert.Single(await desktop.Planning.ListTasksAsync(other.Id)).Title);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task CreateAsync_RejectsCorruptDatabaseWithoutReplacingIt()
    {
        var root = CreateTestDirectory();
        var path = Path.Combine(root, "workspace.db");
        var original = "this is not a SQLite database"u8.ToArray();
        try
        {
            await File.WriteAllBytesAsync(path, original);

            await Assert.ThrowsAnyAsync<Exception>(() => DesktopServices.CreateAsync(path));

            Assert.Equal(original, await File.ReadAllBytesAsync(path));
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            Directory.Delete(root, recursive: true);
        }
    }

    private static string CreateTestDirectory()
    {
        var path = Path.Combine(Path.GetTempPath(), "projectbrain-desktop-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        return path;
    }
}
