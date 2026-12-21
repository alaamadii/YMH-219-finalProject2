using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using ProjectBrain.Application.Projects;
using ProjectBrain.Domain.Activity;
using ProjectBrain.Domain.Projects;

namespace ProjectBrain.Infrastructure.Persistence;

public sealed partial class SqliteProjectRepository
{
    public async Task<SavedSetup> LoadSetupAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var row = await db.Projects.AsNoTracking().Include(p => p.DevelopmentPhase)
            .SingleOrDefaultAsync(p => p.Id == id, cancellationToken) ?? throw new ProjectNotFoundException(id);
        var details = row.SetupJson == null ? new ProjectDetails() :
            JsonSerializer.Deserialize<ProjectDetails>(row.SetupJson) ?? throw new InvalidDataException("Invalid project details.");
        return new(id, row.Revision, row.DevelopmentPhase.Revision,
            new(row.Name, row.Description, (ProjectDevelopmentPhase)row.DevelopmentPhase.Phase, details));
    }

    public async Task<Guid> SaveSetupAsync(ProjectSetup setup, SavedSetup? original = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(setup);
        setup.Validate();
        var now = DateTimeOffset.UtcNow;
        var json = JsonSerializer.Serialize(setup.Details);
        if (original == null)
        {
            var created = SoftwareProject.Create(setup.Name, setup.Description, now);
            await InsertAsync(created, setup.Phase, json, cancellationToken);
            return created.Id;
        }

        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var row = await db.Projects.Include(p => p.DevelopmentPhase)
            .SingleOrDefaultAsync(p => p.Id == original.ProjectId, cancellationToken)
            ?? throw new ProjectNotFoundException(original.ProjectId);
        var phase = row.DevelopmentPhase;
        if (row.Revision != original.Revision || phase.Revision != original.PhaseRevision)
            throw new ProjectConcurrencyException("Project or phase changed. Reopen the wizard to review the latest values.");

        var project = SoftwareProject.Rehydrate(row.Id, row.Name, row.Description, (ProjectLifecycle)row.Lifecycle,
            row.CreatedAtUtc, row.UpdatedAtUtc);
        project.UpdateDetails(setup.Name, setup.Description, now);
        var state = ProjectDevelopmentPhaseState.Rehydrate(row.Id, (ProjectDevelopmentPhase)phase.Phase, phase.UpdatedAtUtc);
        state.ChangePhase(setup.Phase, now);
        if (phase.Phase != (int)state.Phase)
        {
            phase.Phase = (int)state.Phase;
            phase.UpdatedAtUtc = state.UpdatedAtUtc;
            phase.Revision = checked(phase.Revision + 1);
        }
        row.Name = project.Name;
        row.Description = project.Description;
        row.SetupJson = json;
        row.UpdatedAtUtc = project.UpdatedAtUtc;
        row.Revision = checked(row.Revision + 1);
        db.ActivityEvents.Add(SqliteActivityEventStore.Row(row.Id, ActivityKind.Updated, ActivityEntityType.Project,
            row.Id, ActivityOrigin.UserAction, "Project setup updated.", now));
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return row.Id;
    }
}
