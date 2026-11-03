# P2.2 — Versioned SQLite initialization

**Status:** Draft PR, CI not yet verified. Requires owner review.

## Startup sequence
1. Resolve a per-user location under `LocalApplicationData/ProjectBrainLite/projectbrain.db`. Callers may pass an explicit path for isolated testing.
2. Create its parent directory and open SQLite with foreign keys enabled and a 30-second busy timeout.
3. Run `PRAGMA quick_check`; refuse migration on a detected corrupt database.
4. Query EF migration history. If a pre-existing nonempty database has pending migrations, create a unique SQLite **online backup** before any schema mutation. If backup fails, abort migration.
5. Apply versioned migrations using EF Core `MigrateAsync`; never use `EnsureCreated` in production.
6. Request WAL journal mode after migrations. SQLite may retain WAL sidecar files; never copy only the main DB file for backup while a connection is active.

## Initial schema
`202611030001_InitialSchema` defines projects, milestones, tasks, dependencies, knowledge, decisions and evidence, project-scoped foreign keys, CHECK constraints and indexes. A test-only `EnsureCreated` path remains for isolated schema tests; production startup uses migration history.

## Security and reliability
- Connection strings use `SqliteConnectionStringBuilder`, not string interpolation.
- SQLite is a local single-writer database. WAL improves concurrent reads, not multi-user server scalability.
- Pre-migration backups are generated alongside the database with unpredictable unique names. They can contain sensitive project data: filesystem access permissions, backup retention, encryption and restoration workflow must be reviewed before production release.
- `quick_check` is a fast integrity signal, not a full forensic check or a guarantee against storage failure.
- Migration is not invoked from the domain or UI constructors. The composition root must explicitly await initialization and surface errors to users.
- The first migration is **hand-authored** against the P2.1 schema. Before adding the next migration, generate and review the EF Core model snapshot using the pinned tooling, and compare the model and live schema. Until that is done, do not assume EF `migrations add` can safely compute incremental diffs.
- Production application startup wiring, backup restore UX, migration failure recovery, cross-process startup lock, disk-full tests, encryption-at-rest and multi-process contention are **not yet complete**. Do not claim production readiness.

## Verification
- Integration tests exercise initial migration, repeat initialization, applied migration history and FK enforcement against an on-disk SQLite database.
- Review schema parity, CI and operational recovery behavior before merging.
- Manual validation on Windows is still required.
