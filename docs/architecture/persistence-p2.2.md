# P2.2 — Versioned SQLite initialization

**Status:** Initial implementation merged in PR #10, hardening merged in PR #15, and separate forward-only development-phase schema/data migrations merged in PR #22. Fresh and legacy upgrade paths are covered by real SQLite tests.

## Startup sequence
1. Resolve a per-user location under `LocalApplicationData/ProjectBrainLite/projectbrain.db`. Callers may pass an explicit path for isolated testing.
2. Create its parent directory, acquire a bounded cross-process file lock, and open SQLite with foreign keys enabled plus 30-second connection/command timeouts.
3. Run `PRAGMA quick_check` and `PRAGMA foreign_key_check`; refuse migration on detected corruption or broken relationships.
4. Query EF migration history. If a pre-existing nonempty database has pending migrations, create a unique SQLite **online backup** before any schema mutation. If backup fails, abort migration.
5. Apply versioned migrations using EF Core `MigrateAsync`; never use `EnsureCreated` in production.
6. Request WAL journal mode after migrations. SQLite may retain WAL sidecar files; never copy only the main DB file for backup while a connection is active. Failed opens are removed from the connection pool so a corrupt file is not left locked.

## Initial schema
`202611030001_InitialSchema` defines the original schema. `20261105061737_HardenPersistenceModel` adds project/task revision tokens and stronger text/state constraints without rewriting the applied initial migration. `20261203165021_CompleteProjectContentPersistence` adds revision tokens and positive-value constraints for mutable milestone, knowledge, and decision aggregates. `20261204151534_AddActivityTimeline` adds the project-owned immutable activity table without manufacturing historical rows. `20261205075437_AddKnowledgeTags` adds normalized project/knowledge-owned tags without changing existing knowledge content. `20261205125549_AddContentSoftArchive` adds nullable child archive timestamps so existing rows remain active. `20261212125228_AddProjectDevelopmentPhase` creates the one-to-one constrained phase table, and `20261212125340_BackfillProjectDevelopmentPhase` separately initializes existing projects to Unknown using recorded timestamps. A test-only `EnsureCreated` path remains for isolated schema tests; production startup uses migration history.

## Security and reliability
- Connection strings use `SqliteConnectionStringBuilder`, not string interpolation.
- SQLite is a local single-writer database. WAL improves concurrent reads, not multi-user server scalability.
- Pre-migration backups are generated alongside the database with unpredictable unique names. They can contain sensitive project data: filesystem access permissions, backup retention, encryption and restoration workflow must be reviewed before production release.
- `quick_check` is a fast integrity signal, not a full forensic check or a guarantee against storage failure.
- Migration is not invoked from the domain or UI constructors. The composition root must explicitly await initialization and surface errors to users.
- The first migration remains hand-authored and uses a legacy nonstandard timestamp ID. The audit adds a reviewed EF model snapshot and pinned local `dotnet-ef` tool so future diffs are incremental. Do not rename the applied migration or its history row.
- Production application startup wiring, backup restore UX, retention, disk-full/permission-failure tests, and encryption-at-rest are **not yet complete**. Do not claim production readiness.

## Verification
- Integration tests exercise fresh creation, repeat and concurrent initialization, v1-to-v2 migration with data preservation, pre-migration backup contents, malformed legacy rollback, corrupt-file preservation, migration/model parity, WAL, timeouts, and FK enforcement against on-disk SQLite databases.
- Review schema parity, CI and operational recovery behavior before merging.
- Manual validation on Windows is still required.
