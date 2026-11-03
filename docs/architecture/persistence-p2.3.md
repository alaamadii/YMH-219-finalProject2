# P2.3 — Repository boundary, first vertical slice

**Status:** Draft PR, CI and owner review required.

## Delivered slice
- `IProjectRepository` in Application is a persistence port, independent of EF Core.
- `SqliteProjectRepository` maps a validated `SoftwareProject` to a database row on insert.
- Read methods return immutable `ProjectRecord` DTOs rather than EF tracked entities or incorrectly rehydrated domain aggregates.
- `ProjectBrainContextFactory` creates a new context per operation; the composition root must call `LocalDatabase.InitializeAsync` first.
- List queries use no-tracking projection, deterministic name+ID ordering, and a maximum page size of 200. Offset pagination is suitable for small local project catalogs; keyset pagination can be considered when profiling shows need.
- Database uniqueness and foreign key constraints remain enforced. Repository methods accept cancellation tokens.

## Boundaries and risks
- This is **the first P2.3 slice**, not full P2.3 completion. Task/milestone/knowledge/decision/evidence repositories, update operations, transactions and domain rehydration remain outstanding.
- Domain constructors currently generate IDs and do not expose rehydration factories. Never fake rehydration by calling `Create` (it would change identity and timestamps). Plan explicit validated reconstruction APIs before adding mutable aggregates.
- Reads do not mutate or validate stored domain lifecycle; DTOs are read-only snapshots. Application services must enforce archived-project restrictions on future child writes.
- SQLite is single-writer; context-per-operation is not a substitute for optimistic concurrency, transaction handling or cross-process locks.
- CI integration tests use a migrated on-disk SQLite database; they verify add/read, stable bounded listing and duplicate-ID rejection.
- Do not expose direct file paths, raw SQL or database entities to UI. Do not claim user-facing CRUD is ready.

## Next slice
Validated domain rehydration, version/concurrency strategy, project updates, and project-scoped task repositories with atomic dependency graph changes.
