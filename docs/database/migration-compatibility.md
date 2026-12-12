# Database migration and compatibility guide

Production initialization uses EF Core migrations, never `EnsureCreated`. The supported migration chain is:

1. `202611030001_InitialSchema`
2. `20261105061737_HardenPersistenceModel`
3. `20261203165021_CompleteProjectContentPersistence`
4. `20261204151534_AddActivityTimeline`
5. `20261205075437_AddKnowledgeTags`
6. `20261205125549_AddContentSoftArchive`
7. `20261212125228_AddProjectDevelopmentPhase`
8. `20261212125340_BackfillProjectDevelopmentPhase`

Before applying pending migrations to an existing database, initialization runs `PRAGMA quick_check` and creates a SQLite online pre-migration backup. Migration failure is fail-closed. Existing activity history is not inferred when the timeline table is added. The archive migration adds nullable timestamps, so every existing child record remains active after upgrade. Development-phase schema and data backfill are separate forward migrations; existing projects receive Unknown with their recorded project update timestamp and revision 1.

The application currently supports the exact current schema for explicit restore. Older manual backups are not silently upgraded during restore. To recover one, preserve the original file, use a matching historical application version, then follow reviewed forward migrations.

Never rename or replace an applied migration. Add forward migrations, review generated SQL and model snapshots, run the real-SQLite upgrade test, and verify:

```powershell
dotnet ef migrations has-pending-model-changes --project src/ProjectBrain.Infrastructure/ProjectBrain.Infrastructure.csproj --startup-project src/ProjectBrain.Infrastructure/ProjectBrain.Infrastructure.csproj --context ProjectBrainDbContext --configuration Release --no-build
```

SQLite is not encrypted by default. Migration backups and active databases contain project content and require appropriate Windows file permissions.
