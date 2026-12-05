using ProjectBrain.Domain.Knowledge;
using Xunit;

namespace ProjectBrain.Tests;

public sealed class KnowledgeDomainTests
{
    [Fact]
    public void KnowledgeTag_NormalizesAndRejectsUnsafeCharacters()
    {
        Assert.Equal("dotnet-10", new KnowledgeTag(" DOTNET-10 ").Name);
        Assert.Equal("architecture.core", new KnowledgeTag("architecture.core").Name);
        Assert.Throws<ArgumentException>(() => new KnowledgeTag("two words"));
        Assert.Throws<ArgumentException>(() => new KnowledgeTag(""));
        Assert.Throws<ArgumentException>(() => new KnowledgeTag(new string('x', 41)));
    }

    private static readonly Guid ProjectId = Guid.Parse("dce7d9e4-571e-4a24-bdc5-67caa0375c77");
    private static readonly DateTimeOffset T0 = new(2026, 11, 2, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void KnowledgeEntry_StoresProjectAndTrimsText()
    {
        var entry = KnowledgeEntry.Create(ProjectId, " Architecture ", " Local-first ", T0);
        Assert.Equal(ProjectId, entry.ProjectId);
        Assert.Equal("Architecture", entry.Title);
        Assert.Equal("Local-first", entry.Content);
        Assert.NotEqual(Guid.Empty, entry.Id);
    }

    [Fact]
    public void KnowledgeEntry_InvalidEditDoesNotPartiallyMutate()
    {
        var entry = KnowledgeEntry.Create(ProjectId, "Before", "Existing", T0);
        Assert.Throws<ArgumentException>(() => entry.Update("After", " ", T0.AddMinutes(1)));
        Assert.Equal("Before", entry.Title);
        Assert.Equal("Existing", entry.Content);
        Assert.Equal(T0, entry.UpdatedAtUtc);
    }

    [Fact]
    public void KnowledgeEntry_RejectsBackdatedUpdate()
    {
        var entry = KnowledgeEntry.Create(ProjectId, "Title", "Content", T0);
        Assert.Throws<ArgumentOutOfRangeException>(() => entry.Update("New", "Content", T0.AddSeconds(-1)));
    }

    [Fact]
    public void Decision_RequiresContextAndRationale()
    {
        Assert.Throws<ArgumentException>(() => TechnicalDecision.Create(ProjectId, "SQLite", "", "Offline"));
        Assert.Throws<ArgumentException>(() => TechnicalDecision.Create(ProjectId, "SQLite", "Local data", " "));
    }

    [Fact]
    public void Decision_TracksAcceptedAndSupersededWithoutPretendingImplementation()
    {
        var decision = TechnicalDecision.Create(ProjectId, "SQLite", "Offline", "Simple local database", now: T0);
        Assert.Equal(DecisionStatus.Proposed, decision.Status);
        Assert.Throws<InvalidOperationException>(() => decision.ChangeStatus(DecisionStatus.Superseded, T0.AddMinutes(1)));
        decision.ChangeStatus(DecisionStatus.Accepted, T0.AddMinutes(1));
        decision.ChangeStatus(DecisionStatus.Superseded, T0.AddMinutes(2));
        Assert.Throws<InvalidOperationException>(() => decision.UpdateDetails("Changed", "Context", "Rationale", null, null, T0.AddMinutes(3)));
    }

    [Fact]
    public void Decision_InvalidEditIsAtomic()
    {
        var decision = TechnicalDecision.Create(ProjectId, "Old", "Context", "Rationale", now: T0);
        Assert.Throws<ArgumentException>(() => decision.UpdateDetails("New", "New context", " ", null, null, T0.AddMinutes(1)));
        Assert.Equal("Old", decision.Title);
        Assert.Equal(T0, decision.UpdatedAtUtc);
    }

    [Theory]
    [InlineData("file:///C:/private.txt")]
    [InlineData("javascript:alert(1)")]
    [InlineData("https://user:password@example.com/test")]
    [InlineData("/relative/path")]
    public void Evidence_RejectsUnsafeUrl(string url)
        => Assert.Throws<ArgumentException>(() => EvidenceReference.Create(ProjectId, EvidenceKind.Commit, "Source", url));

    [Fact]
    public void Evidence_IsAUserSuppliedReferenceNotVerifiedProof()
    {
        var taskId = Guid.NewGuid();
        var evidence = EvidenceReference.Create(ProjectId, EvidenceKind.TestRun, "CI results", "https://github.com/example/repo/actions/runs/1", taskId, T0);
        Assert.Equal(ProjectId, evidence.ProjectId);
        Assert.Equal(taskId, evidence.TaskId);
        Assert.Equal(EvidenceKind.TestRun, evidence.Kind);
        Assert.Equal("https", evidence.Url.Scheme);
    }

    [Fact]
    public void Evidence_RejectsInvalidProjectTaskAndKind()
    {
        Assert.Throws<ArgumentException>(() => EvidenceReference.Create(Guid.Empty, EvidenceKind.Document, "Doc", "https://example.com"));
        Assert.Throws<ArgumentException>(() => EvidenceReference.Create(ProjectId, EvidenceKind.Document, "Doc", "https://example.com", Guid.Empty));
        Assert.Throws<ArgumentOutOfRangeException>(() => EvidenceReference.Create(ProjectId, (EvidenceKind)999, "Doc", "https://example.com"));
    }
}
