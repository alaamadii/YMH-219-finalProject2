using Microsoft.EntityFrameworkCore;
using ProjectBrain.Domain.Knowledge;

namespace ProjectBrain.Infrastructure.Persistence;

/// <summary>Local relational schema; aggregate mapping remains in focused persistence stores.</summary>
public sealed class ProjectBrainDbContext(DbContextOptions<ProjectBrainDbContext> options) : DbContext(options)
{
    public DbSet<ProjectRow> Projects => Set<ProjectRow>();
    public DbSet<ProjectDevelopmentPhaseRow> ProjectDevelopmentPhases => Set<ProjectDevelopmentPhaseRow>();
    public DbSet<MilestoneRow> Milestones => Set<MilestoneRow>();
    public DbSet<TaskRow> Tasks => Set<TaskRow>();
    public DbSet<TaskDependencyRow> TaskDependencies => Set<TaskDependencyRow>();
    public DbSet<KnowledgeRow> Knowledge => Set<KnowledgeRow>();
    public DbSet<KnowledgeTagRow> KnowledgeTags => Set<KnowledgeTagRow>();
    public DbSet<DecisionRow> Decisions => Set<DecisionRow>();
    public DbSet<EvidenceRow> Evidence => Set<EvidenceRow>();
    public DbSet<ActivityEventRow> ActivityEvents => Set<ActivityEventRow>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<ProjectRow>(b =>
        {
            b.ToTable("projects", t =>
            {
                t.HasCheckConstraint("ck_project_lifecycle", "Lifecycle BETWEEN 0 AND 4");
                t.HasCheckConstraint("ck_project_name", "length(trim(Name)) BETWEEN 1 AND 120");
                t.HasCheckConstraint("ck_project_description", "length(Description) <= 2000");
                t.HasCheckConstraint("ck_project_revision", "Revision > 0");
            });
            b.HasKey(x => x.Id);
            b.Property(x => x.Name).HasMaxLength(120).IsRequired();
            b.Property(x => x.Description).HasMaxLength(2000).IsRequired();
            b.Property(x => x.Revision).HasDefaultValue(1L).IsConcurrencyToken();
            b.HasIndex(x => x.UpdatedAtUtc);
        });
        modelBuilder.Entity<ProjectDevelopmentPhaseRow>(b =>
        {
            b.ToTable("project_development_phases", t =>
            {
                t.HasCheckConstraint("ck_project_development_phase", "Phase BETWEEN 0 AND 4");
                t.HasCheckConstraint("ck_project_development_phase_revision", "Revision > 0");
            });
            b.HasKey(x => x.ProjectId);
            b.Property(x => x.Revision).HasDefaultValue(1L).IsConcurrencyToken();
            b.HasOne(x => x.Project)
                .WithOne(x => x.DevelopmentPhase)
                .HasForeignKey<ProjectDevelopmentPhaseRow>(x => x.ProjectId)
                .OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<MilestoneRow>(b =>
        {
            b.ToTable("milestones", t =>
            {
                t.HasCheckConstraint("ck_milestone_status", "Status BETWEEN 0 AND 2");
                t.HasCheckConstraint("ck_milestone_title", "length(trim(Title)) BETWEEN 1 AND 120");
                t.HasCheckConstraint("ck_milestone_description", "length(Description) <= 2000");
                t.HasCheckConstraint("ck_milestone_revision", "Revision > 0");
                t.HasCheckConstraint("ck_milestone_archived", "ArchivedAtUtcTicks IS NULL OR ArchivedAtUtcTicks > 0");
            });
            b.HasKey(x => x.Id);
            b.HasAlternateKey(x => new { x.ProjectId, x.Id });
            b.Property(x => x.Title).HasMaxLength(120).IsRequired();
            b.Property(x => x.Description).HasMaxLength(2000).IsRequired();
            b.Property(x => x.Revision).HasDefaultValue(1L).IsConcurrencyToken();
            b.HasOne(x => x.Project).WithMany(x => x.Milestones).HasForeignKey(x => x.ProjectId).OnDelete(DeleteBehavior.Cascade);
            b.HasIndex(x => new { x.ProjectId, x.Status });
            b.HasIndex(x => new { x.ProjectId, x.ArchivedAtUtcTicks });
        });
        modelBuilder.Entity<TaskRow>(b =>
        {
            b.ToTable("tasks", t =>
            {
                t.HasCheckConstraint("ck_task_status", "Status BETWEEN 0 AND 4");
                t.HasCheckConstraint("ck_task_priority", "Priority BETWEEN 0 AND 3");
                t.HasCheckConstraint("ck_task_title", "length(trim(Title)) BETWEEN 1 AND 160");
                t.HasCheckConstraint("ck_task_description", "length(Description) <= 4000");
                t.HasCheckConstraint("ck_task_block", "(Status = 2 AND BlockReason IS NOT NULL AND length(trim(BlockReason)) BETWEEN 1 AND 1000) OR (Status <> 2 AND BlockReason IS NULL)");
                t.HasCheckConstraint("ck_task_revision", "Revision > 0");
                t.HasCheckConstraint("ck_task_archived", "ArchivedAtUtcTicks IS NULL OR ArchivedAtUtcTicks > 0");
            });
            b.HasKey(x => x.Id);
            b.HasAlternateKey(x => new { x.ProjectId, x.Id });
            b.Property(x => x.Title).HasMaxLength(160).IsRequired();
            b.Property(x => x.Description).HasMaxLength(4000).IsRequired();
            b.Property(x => x.BlockReason).HasMaxLength(1000);
            b.Property(x => x.Revision).HasDefaultValue(1L).IsConcurrencyToken();
            b.HasOne(x => x.Project).WithMany(x => x.Tasks).HasForeignKey(x => x.ProjectId).OnDelete(DeleteBehavior.Cascade);
            b.HasOne(x => x.Milestone).WithMany().HasForeignKey(x => new { x.ProjectId, x.MilestoneId })
                .HasPrincipalKey(x => new { x.ProjectId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            b.HasIndex(x => new { x.ProjectId, x.Status, x.Priority });
            b.HasIndex(x => new { x.ProjectId, x.DueAtUtc });
            b.HasIndex(x => new { x.ProjectId, x.ArchivedAtUtcTicks });
        });
        modelBuilder.Entity<TaskDependencyRow>(b =>
        {
            b.ToTable("task_dependencies", t => t.HasCheckConstraint("ck_no_self_dependency", "TaskId <> PrerequisiteId"));
            b.HasKey(x => new { x.ProjectId, x.TaskId, x.PrerequisiteId });
            b.HasOne<TaskRow>().WithMany().HasForeignKey(x => new { x.ProjectId, x.TaskId })
                .HasPrincipalKey(x => new { x.ProjectId, x.Id }).OnDelete(DeleteBehavior.Cascade);
            b.HasOne<TaskRow>().WithMany().HasForeignKey(x => new { x.ProjectId, x.PrerequisiteId })
                .HasPrincipalKey(x => new { x.ProjectId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            b.HasIndex(x => new { x.ProjectId, x.PrerequisiteId });
        });
        modelBuilder.Entity<KnowledgeRow>(b =>
        {
            b.ToTable("knowledge", t =>
            {
                t.HasCheckConstraint("ck_knowledge_title", "length(trim(Title)) BETWEEN 1 AND 160");
                t.HasCheckConstraint("ck_knowledge_content", "length(trim(Content)) BETWEEN 1 AND 12000");
                t.HasCheckConstraint("ck_knowledge_revision", "Revision > 0");
                t.HasCheckConstraint("ck_knowledge_archived", "ArchivedAtUtcTicks IS NULL OR ArchivedAtUtcTicks > 0");
            });
            b.HasKey(x => x.Id);
            b.HasAlternateKey(x => new { x.ProjectId, x.Id });
            b.Property(x => x.Title).HasMaxLength(160).IsRequired();
            b.Property(x => x.Content).HasMaxLength(12000).IsRequired();
            b.Property(x => x.Revision).HasDefaultValue(1L).IsConcurrencyToken();
            b.HasOne<ProjectRow>().WithMany().HasForeignKey(x => x.ProjectId).OnDelete(DeleteBehavior.Cascade);
            b.HasIndex(x => new { x.ProjectId, x.UpdatedAtUtc });
            b.HasIndex(x => new { x.ProjectId, x.ArchivedAtUtcTicks });
        });
        modelBuilder.Entity<KnowledgeTagRow>(b =>
        {
            b.ToTable("knowledge_tags", t =>
                t.HasCheckConstraint("ck_knowledge_tag_name", "length(Name) BETWEEN 1 AND 40 AND Name = lower(trim(Name))"));
            b.HasKey(x => new { x.ProjectId, x.KnowledgeId, x.Name });
            b.Property(x => x.Name).HasMaxLength(KnowledgeTag.MaximumLength).IsRequired();
            b.HasOne(x => x.Knowledge).WithMany(x => x.Tags)
                .HasForeignKey(x => new { x.ProjectId, x.KnowledgeId })
                .HasPrincipalKey(x => new { x.ProjectId, x.Id })
                .OnDelete(DeleteBehavior.Cascade);
            b.HasIndex(x => new { x.ProjectId, x.Name });
        });
        modelBuilder.Entity<DecisionRow>(b =>
        {
            b.ToTable("decisions", t =>
            {
                t.HasCheckConstraint("ck_decision_status", "Status BETWEEN 0 AND 3");
                t.HasCheckConstraint("ck_decision_title", "length(trim(Title)) BETWEEN 1 AND 160");
                t.HasCheckConstraint("ck_decision_context", "length(trim(Context)) BETWEEN 1 AND 4000");
                t.HasCheckConstraint("ck_decision_rationale", "length(trim(Rationale)) BETWEEN 1 AND 4000");
                t.HasCheckConstraint("ck_decision_alternatives", "length(Alternatives) <= 4000");
                t.HasCheckConstraint("ck_decision_consequences", "length(Consequences) <= 4000");
                t.HasCheckConstraint("ck_decision_revision", "Revision > 0");
                t.HasCheckConstraint("ck_decision_archived", "ArchivedAtUtcTicks IS NULL OR ArchivedAtUtcTicks > 0");
            });
            b.HasKey(x => x.Id);
            b.Property(x => x.Title).HasMaxLength(160).IsRequired();
            b.Property(x => x.Context).HasMaxLength(4000).IsRequired();
            b.Property(x => x.Rationale).HasMaxLength(4000).IsRequired();
            b.Property(x => x.Alternatives).HasMaxLength(4000).IsRequired();
            b.Property(x => x.Consequences).HasMaxLength(4000).IsRequired();
            b.Property(x => x.Revision).HasDefaultValue(1L).IsConcurrencyToken();
            b.HasOne<ProjectRow>().WithMany().HasForeignKey(x => x.ProjectId).OnDelete(DeleteBehavior.Cascade);
            b.HasIndex(x => new { x.ProjectId, x.Status });
            b.HasIndex(x => new { x.ProjectId, x.ArchivedAtUtcTicks });
        });
        modelBuilder.Entity<EvidenceRow>(b =>
        {
            b.ToTable("evidence", t =>
            {
                t.HasCheckConstraint("ck_evidence_kind", "Kind BETWEEN 0 AND 4");
                t.HasCheckConstraint("ck_evidence_label", "length(trim(Label)) BETWEEN 1 AND 160");
                t.HasCheckConstraint("ck_evidence_url", "length(Url) BETWEEN 1 AND 2048");
                t.HasCheckConstraint("ck_evidence_archived", "ArchivedAtUtcTicks IS NULL OR ArchivedAtUtcTicks > 0");
            });
            b.HasKey(x => x.Id);
            b.Property(x => x.Label).HasMaxLength(160).IsRequired();
            b.Property(x => x.Url).HasMaxLength(2048).IsRequired();
            b.HasOne<ProjectRow>().WithMany().HasForeignKey(x => x.ProjectId).OnDelete(DeleteBehavior.Cascade);
            b.HasOne<TaskRow>().WithMany().HasForeignKey(x => new { x.ProjectId, x.TaskId })
                .HasPrincipalKey(x => new { x.ProjectId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            b.HasIndex(x => new { x.ProjectId, x.TaskId });
            b.HasIndex(x => new { x.ProjectId, x.ArchivedAtUtcTicks });
        });
        modelBuilder.Entity<ActivityEventRow>(b =>
        {
            b.ToTable("activity_events", t =>
            {
                t.HasCheckConstraint("ck_activity_kind", "Kind BETWEEN 0 AND 4");
                t.HasCheckConstraint("ck_activity_entity_type", "EntityType BETWEEN 0 AND 7");
                t.HasCheckConstraint("ck_activity_origin", "Origin BETWEEN 0 AND 1");
                t.HasCheckConstraint("ck_activity_summary", "length(trim(Summary)) BETWEEN 1 AND 500");
            });
            b.HasKey(x => x.Id);
            b.Property(x => x.Summary).HasMaxLength(500).IsRequired();
            b.HasOne<ProjectRow>().WithMany().HasForeignKey(x => x.ProjectId).OnDelete(DeleteBehavior.Cascade);
            b.HasIndex(x => new { x.ProjectId, x.OccurredAtUtcTicks });
            b.HasIndex(x => new { x.ProjectId, x.EntityType, x.RelatedEntityId });
        });
    }
}
