using ProjectBrain.Domain.Projects;
using Xunit;

namespace ProjectBrain.Tests;

public sealed class ProjectDevelopmentPhaseTests
{
    private static readonly Guid ProjectId = Guid.Parse("95c428e8-bcdb-44f4-bbc2-c10c0907aa65");
    private static readonly DateTimeOffset T0 = new(2026, 12, 12, 8, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Create_StartsAtUnknownForAProject()
    {
        var state = ProjectDevelopmentPhaseState.Create(ProjectId, T0);

        Assert.Equal(ProjectId, state.ProjectId);
        Assert.Equal(ProjectDevelopmentPhase.Unknown, state.Phase);
        Assert.Equal(T0, state.UpdatedAtUtc);
    }

    [Fact]
    public void ChangePhase_AllowsSequentialForwardProgress()
    {
        var state = ProjectDevelopmentPhaseState.Create(ProjectId, T0);

        state.ChangePhase(ProjectDevelopmentPhase.Requirements, T0.AddMinutes(1));
        state.ChangePhase(ProjectDevelopmentPhase.Design, T0.AddMinutes(2));
        state.ChangePhase(ProjectDevelopmentPhase.Implementation, T0.AddMinutes(3));
        state.ChangePhase(ProjectDevelopmentPhase.Testing, T0.AddMinutes(4));

        Assert.Equal(ProjectDevelopmentPhase.Testing, state.Phase);
        Assert.Equal(T0.AddMinutes(4), state.UpdatedAtUtc);
    }

    [Theory]
    [InlineData(ProjectDevelopmentPhase.Design, ProjectDevelopmentPhase.Requirements)]
    [InlineData(ProjectDevelopmentPhase.Implementation, ProjectDevelopmentPhase.Design)]
    [InlineData(ProjectDevelopmentPhase.Testing, ProjectDevelopmentPhase.Implementation)]
    public void ChangePhase_AllowsOneStepBackForRework(
        ProjectDevelopmentPhase current,
        ProjectDevelopmentPhase previous)
    {
        var state = CreateStateAt(current);

        state.ChangePhase(previous, T0.AddMinutes(10));

        Assert.Equal(previous, state.Phase);
        Assert.Equal(T0.AddMinutes(10), state.UpdatedAtUtc);
    }

    [Theory]
    [InlineData(ProjectDevelopmentPhase.Unknown, ProjectDevelopmentPhase.Design)]
    [InlineData(ProjectDevelopmentPhase.Unknown, ProjectDevelopmentPhase.Testing)]
    [InlineData(ProjectDevelopmentPhase.Requirements, ProjectDevelopmentPhase.Unknown)]
    [InlineData(ProjectDevelopmentPhase.Design, ProjectDevelopmentPhase.Testing)]
    [InlineData(ProjectDevelopmentPhase.Implementation, ProjectDevelopmentPhase.Requirements)]
    [InlineData(ProjectDevelopmentPhase.Testing, ProjectDevelopmentPhase.Design)]
    public void ChangePhase_RejectsSkippedOrUnapprovedTransitionWithoutMutation(
        ProjectDevelopmentPhase current,
        ProjectDevelopmentPhase next)
    {
        var state = CreateStateAt(current);
        var originalUpdatedAtUtc = state.UpdatedAtUtc;

        Assert.Throws<InvalidOperationException>(() =>
            state.ChangePhase(next, T0.AddMinutes(10)));

        Assert.Equal(current, state.Phase);
        Assert.Equal(originalUpdatedAtUtc, state.UpdatedAtUtc);
    }

    [Fact]
    public void ChangePhase_RejectsUndefinedPhaseAndBackdatedTimestampWithoutMutation()
    {
        var state = ProjectDevelopmentPhaseState.Create(ProjectId, T0);

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            state.ChangePhase((ProjectDevelopmentPhase)999, T0.AddMinutes(1)));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            state.ChangePhase(ProjectDevelopmentPhase.Requirements, T0.AddSeconds(-1)));

        Assert.Equal(ProjectDevelopmentPhase.Unknown, state.Phase);
        Assert.Equal(T0, state.UpdatedAtUtc);
    }

    [Fact]
    public void Create_RejectsEmptyProjectId()
        => Assert.Throws<ArgumentException>(() =>
            ProjectDevelopmentPhaseState.Create(Guid.Empty, T0));

    [Fact]
    public void Rehydrate_PreservesPersistedIdentityPhaseAndTimestamp()
    {
        var state = ProjectDevelopmentPhaseState.Rehydrate(
            ProjectId,
            ProjectDevelopmentPhase.Implementation,
            T0);

        Assert.Equal(ProjectId, state.ProjectId);
        Assert.Equal(ProjectDevelopmentPhase.Implementation, state.Phase);
        Assert.Equal(T0, state.UpdatedAtUtc);
    }

    [Fact]
    public void Rehydrate_RejectsInvalidPersistedState()
    {
        Assert.Throws<ArgumentException>(() => ProjectDevelopmentPhaseState.Rehydrate(
            Guid.Empty,
            ProjectDevelopmentPhase.Unknown,
            T0));
        Assert.Throws<ArgumentOutOfRangeException>(() => ProjectDevelopmentPhaseState.Rehydrate(
            ProjectId,
            (ProjectDevelopmentPhase)999,
            T0));
        Assert.Throws<ArgumentException>(() => ProjectDevelopmentPhaseState.Rehydrate(
            ProjectId,
            ProjectDevelopmentPhase.Unknown,
            T0.ToOffset(TimeSpan.FromHours(3))));
    }

    private static ProjectDevelopmentPhaseState CreateStateAt(ProjectDevelopmentPhase phase)
    {
        var state = ProjectDevelopmentPhaseState.Create(ProjectId, T0);
        if (phase >= ProjectDevelopmentPhase.Requirements)
            state.ChangePhase(ProjectDevelopmentPhase.Requirements, T0.AddMinutes(1));
        if (phase >= ProjectDevelopmentPhase.Design)
            state.ChangePhase(ProjectDevelopmentPhase.Design, T0.AddMinutes(2));
        if (phase >= ProjectDevelopmentPhase.Implementation)
            state.ChangePhase(ProjectDevelopmentPhase.Implementation, T0.AddMinutes(3));
        if (phase >= ProjectDevelopmentPhase.Testing)
            state.ChangePhase(ProjectDevelopmentPhase.Testing, T0.AddMinutes(4));
        return state;
    }
}
