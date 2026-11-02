using ProjectBrain.Domain.Projects;
using Xunit;

namespace ProjectBrain.Tests;

public sealed class SoftwareProjectTests
{
    private static readonly DateTimeOffset T0 = new(2026, 11, 2, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Create_InitializesPlannedProjectWithStableIdentity()
    {
        var project = SoftwareProject.Create("  Project Brain  ", "  Notes  ", T0);
        Assert.NotEqual(Guid.Empty, project.Id);
        Assert.Equal("Project Brain", project.Name);
        Assert.Equal("Notes", project.Description);
        Assert.Equal(ProjectLifecycle.Planned, project.Lifecycle);
        Assert.Equal(T0, project.CreatedAtUtc);
        Assert.Equal(T0, project.UpdatedAtUtc);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_RejectsBlankName(string name)
        => Assert.Throws<ArgumentException>(() => SoftwareProject.Create(name));

    [Fact]
    public void Create_RejectsOverlongName()
        => Assert.Throws<ArgumentException>(() => SoftwareProject.Create(new string('x', 121)));

    [Fact]
    public void Create_RejectsOverlongDescription()
        => Assert.Throws<ArgumentException>(() => SoftwareProject.Create("Valid", new string('x', 2001)));

    [Fact]
    public void UpdateDetails_ChangesNameAndTimestamp()
    {
        var project = SoftwareProject.Create("Old", now: T0);
        project.UpdateDetails("New", "Updated", T0.AddMinutes(1));
        Assert.Equal("New", project.Name);
        Assert.Equal(T0.AddMinutes(1), project.UpdatedAtUtc);
    }

    [Fact]
    public void UpdateDetails_InvalidInputDoesNotPartiallyModifyProject()
    {
        var project = SoftwareProject.Create("Old", "Original", T0);
        Assert.Throws<ArgumentException>(() => project.UpdateDetails("New", new string('x', 2001), T0.AddMinutes(1)));
        Assert.Equal("Old", project.Name);
        Assert.Equal("Original", project.Description);
        Assert.Equal(T0, project.UpdatedAtUtc);
    }

    [Fact]
    public void Archive_RequiresRestoreBeforeEditing()
    {
        var project = SoftwareProject.Create("Example", now: T0);
        project.ChangeLifecycle(ProjectLifecycle.Archived, T0.AddMinutes(1));
        Assert.Throws<InvalidOperationException>(() => project.UpdateDetails("Changed", now: T0.AddMinutes(2)));
        project.Restore(T0.AddMinutes(3));
        Assert.Equal(ProjectLifecycle.OnHold, project.Lifecycle);
        project.UpdateDetails("Changed", now: T0.AddMinutes(4));
        Assert.Equal("Changed", project.Name);
    }

    [Fact]
    public void ChangeLifecycle_RejectsUndefinedEnum()
    {
        var project = SoftwareProject.Create("Example", now: T0);
        Assert.Throws<ArgumentOutOfRangeException>(() => project.ChangeLifecycle((ProjectLifecycle)999, T0.AddMinutes(1)));
    }

    [Fact]
    public void ChangeLifecycle_RejectsBackdatedChanges()
    {
        var project = SoftwareProject.Create("Example", now: T0);
        Assert.Throws<ArgumentOutOfRangeException>(() => project.ChangeLifecycle(ProjectLifecycle.Active, T0.AddSeconds(-1)));
        Assert.Equal(ProjectLifecycle.Planned, project.Lifecycle);
    }

    [Fact]
    public void Completed_CannotGoDirectlyToPlanned()
    {
        var project = SoftwareProject.Create("Example", now: T0);
        project.ChangeLifecycle(ProjectLifecycle.Completed, T0.AddMinutes(1));
        Assert.Throws<InvalidOperationException>(() => project.ChangeLifecycle(ProjectLifecycle.Planned, T0.AddMinutes(2)));
    }
}
