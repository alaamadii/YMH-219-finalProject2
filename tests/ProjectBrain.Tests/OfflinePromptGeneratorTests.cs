using ProjectBrain.Application.Planning;
using ProjectBrain.Application.Prompts;
using ProjectBrain.Domain.Planning;
using PlanningTaskStatus = ProjectBrain.Domain.Planning.TaskStatus;
using Xunit;

namespace ProjectBrain.Tests;

public sealed class OfflinePromptGeneratorTests
{
    private static readonly Guid ProjectId = Guid.Parse("99107689-3010-4b8e-882b-ae444344b89e");
    private static readonly DateTimeOffset T0 = new(2026, 12, 4, 8, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Generate_ProducesDeterministicSourceLabeledLocalDraft()
    {
        var task = Snapshot("Implement export", "Create a bounded project package", TaskPriority.High);
        var request = new PromptDraftRequest(
            ProjectId,
            "Project Brain",
            "Local-first workspace",
            PromptType.Feature,
            [task],
            [new PromptContextItem("Decision", "Local storage", "Use SQLite for the MVP.")],
            "Keep imports untrusted.");

        var first = OfflinePromptGenerator.Generate(request);
        var second = OfflinePromptGenerator.Generate(request);

        Assert.Equal(first.Content, second.Content);
        Assert.Equal(first.SecretRiskFindings, second.SecretRiskFindings);
        Assert.False(first.RequiresReview);
        Assert.Contains($"[Task {task.Id}] Implement export", first.Content, StringComparison.Ordinal);
        Assert.Contains("[Decision] Local storage", first.Content, StringComparison.Ordinal);
        Assert.Contains("Keep imports untrusted.", first.Content, StringComparison.Ordinal);
        Assert.Contains("do not claim that code, tests, commands, or verification were performed", first.Content, StringComparison.Ordinal);
        Assert.Contains("locally generated draft", first.Content, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Generate_RedactsRecognizedSecretRisksAndRequiresReview()
    {
        const string fakeKey = "sk-abcdefghijklmnopqrstuvwx";
        var request = new PromptDraftRequest(
            ProjectId,
            "Sensitive project",
            null,
            PromptType.BugFix,
            [],
            [new PromptContextItem("Setup", "Environment", $"api_key={fakeKey}")]);

        var draft = OfflinePromptGenerator.Generate(request);

        Assert.True(draft.RequiresReview);
        Assert.NotEmpty(draft.SecretRiskFindings);
        Assert.DoesNotContain(fakeKey, draft.Content, StringComparison.Ordinal);
        Assert.Contains("[REDACTED SECRET RISK]", draft.Content, StringComparison.Ordinal);
        Assert.Contains(draft.SecretRiskFindings, finding => finding.Source.Contains("Environment", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(PromptType.Feature, "smallest complete vertical slice")]
    [InlineData(PromptType.BugFix, "root cause")]
    [InlineData(PromptType.Refactor, "behavior that must remain unchanged")]
    [InlineData(PromptType.Tests, "failure modes under test")]
    public void Generate_UsesTypeSpecificInstructions(PromptType type, string expected)
    {
        var draft = OfflinePromptGenerator.Generate(new PromptDraftRequest(
            ProjectId,
            "Typed",
            null,
            type,
            [],
            []));

        Assert.Contains(expected, draft.Content, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Generate_RejectsCrossProjectDuplicateUnboundedAndMalformedContext()
    {
        var task = Snapshot("Task", "Description", TaskPriority.Medium);
        var foreign = task with { ProjectId = Guid.NewGuid() };
        Assert.Throws<ArgumentException>(() => OfflinePromptGenerator.Generate(new PromptDraftRequest(
            ProjectId, "Project", null, PromptType.Feature, [foreign], [])));
        Assert.Throws<ArgumentException>(() => OfflinePromptGenerator.Generate(new PromptDraftRequest(
            ProjectId, "Project", null, PromptType.Feature, [task, task], [])));
        Assert.Throws<ArgumentException>(() => OfflinePromptGenerator.Generate(new PromptDraftRequest(
            ProjectId,
            "Project",
            null,
            PromptType.Feature,
            [],
            [new PromptContextItem("Knowledge", "Too large", new string('x', 60_001))])));
        Assert.Throws<ArgumentException>(() => OfflinePromptGenerator.Generate(new PromptDraftRequest(
            ProjectId,
            "Project",
            null,
            PromptType.Feature,
            [],
            [new PromptContextItem("", "Title", "Content")])));
    }

    private static TaskSnapshot Snapshot(string title, string description, TaskPriority priority) => new(
        Guid.NewGuid(),
        ProjectId,
        null,
        title,
        description,
        PlanningTaskStatus.Planned,
        priority,
        null,
        null,
        T0,
        T0,
        1);
}
