using Microsoft.Data.Sqlite;
using ProjectBrain.Application.AI;
using ProjectBrain.Desktop.Ui;
using ProjectBrain.Domain.Planning;
using Xunit;

namespace ProjectBrain.Desktop.Tests;

public sealed class UniversityDemoTests
{
    [Fact]
    public async Task ManualDemoSurvivesRestartRestoreAndReportExport()
    {
        Assert.Throws<ArgumentException>(() => Program.ProfilePath(["--qa-profile", "../existing"]));
        var path = Program.ProfilePath(["--qa-profile", Guid.NewGuid().ToString("N")])!;
        var root = Path.GetDirectoryName(path)!;
        var backup = Path.Combine(root, "term.bak");
        var pdf = Path.Combine(root, "demo.pdf");
        var live = Environment.GetEnvironmentVariable("PROJECTBRAIN_LIVE_UI") == "1";
        try
        {
            Guid id, otherId;
            using (var app = await DesktopServices.CreateAsync(path))
            {
                var project = await app.Projects.CreateAsync("Campus library");
                id = project.Id;
                project = await app.Projects.UpdateDetailsAsync(id, project.Revision, "Campus library", "Track book loans");
                project = await app.Projects.ArchiveAsync(id, project.Revision);
                Assert.Empty(await app.Projects.SearchAsync(null));
                await app.Projects.RestoreAsync(id, project.Revision);
                otherId = (await app.Projects.CreateAsync("Isolated timetable")).Id;
                var release = await app.Planning.CreateMilestoneAsync(id, "Pilot", "", DateTimeOffset.UtcNow.AddDays(7));
                var schema = await app.Planning.CreateTaskAsync(id, "Loan schema", milestoneId: release.Id);
                schema = await app.Planning.MoveTaskAsync(id, schema.Id, schema.Revision, BoardColumn.InProgress);
                await app.Planning.MoveTaskAsync(id, schema.Id, schema.Revision, BoardColumn.Done);
                var pilot = await app.Planning.CreateTaskAsync(id, "Test checkout", "", TaskPriority.High,
                    DateTimeOffset.UtcNow.AddDays(2), release.Id, new TaskPlan(Checklist: "[x] Seed books\n[ ] Check scanner"));
                await app.Planning.AddDependencyAsync(id, pilot.Id, schema.Id);
                pilot = await app.Planning.GetTaskAsync(id, pilot.Id);
                await app.Planning.MoveTaskAsync(id, pilot.Id, pilot.Revision, BoardColumn.Blocked, "Waiting for LIB-42");
                var decision = await app.Knowledge.CreateDecisionAsync(id, "Store loans locally", "Campus pilot",
                    "Offline checkout", "Cloud storage", "Keep backups");
                await app.Knowledge.ChangeDecisionStatusAsync(id, decision.Id, decision.Revision,
                    ProjectBrain.Domain.Knowledge.DecisionStatus.Accepted);
                var context = await app.Assistant.ContextAsync(id, "checkout", new(), pilot.Id);
                Assert.Contains("LIB-42", ProjectAssistant.Prompt(PromptDestination.Handoff, "Resume", context));
                Assert.DoesNotContain("Isolated timetable", context);
                if (live)
                {
                    const string question = "Which ticket blocks Test checkout? Include the exact ticket ID.";
                    var turn = await ProjectAssistant.AskAsync(id, question, ProjectAssistant.Question(id, question, context, []),
                        app.LocalAi, "qwen2.5:1.5b", true, CancellationToken.None);
                    Assert.Contains("LIB-42", turn.Answer, StringComparison.OrdinalIgnoreCase);
                    await app.Assistant.SaveAsync(id, turn, true);
                }
                await app.Recovery.CreateBackupAsync(backup);
                await app.Planning.CreateTaskAsync(id, "Uncommitted rehearsal");
                await app.Recovery.RestoreAsync(backup);
            }
            SqliteConnection.ClearAllPools();
            using var reopened = await DesktopServices.CreateAsync(path);
            var (report, memories, _, tasks) = await reopened.Analyzer.ReadContextAsync(id);
            Assert.Equal(2, tasks.Count);
            Assert.Equal(1, report.Dashboard.Progress!.Finished);
            Assert.Equal(1, report.Dashboard.Progress.Blocked);
            Assert.Equal("1/2", tasks.Single(t => t.Column == BoardColumn.Blocked).SubtaskProgress);
            Assert.Equal(1, Assert.Single(report.Milestones).Finished);
            if (live) Assert.Contains(memories, m => m.Value.Content.Contains("LIB-42", StringComparison.OrdinalIgnoreCase));
            Assert.Empty(await reopened.Knowledge.MemoriesAsync(otherId));
            Assert.Empty(await reopened.Planning.ListTasksAsync(otherId));
            ProjectPdfReportExporter.Export(pdf, await reopened.Projects.GetAsync(id), report.Dashboard,
                await reopened.Planning.ListMilestonesAsync(id), tasks,
                await reopened.Knowledge.SearchDecisionsAsync(id, null, 100, 0),
                await reopened.Knowledge.SearchKnowledgeAsync(id, null, 100, 0));
            Assert.True((await File.ReadAllBytesAsync(pdf)).AsSpan().StartsWith("%PDF-"u8));
            if (Environment.GetEnvironmentVariable("PROJECTBRAIN_UI_CAPTURE") is { Length: > 0 } output)
            {
                Directory.CreateDirectory(output);
                File.Copy(pdf, Path.Combine(output, "campus-library.pdf"), true);
            }
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (Directory.Exists(root)) Directory.Delete(root, true);
        }
    }
}
