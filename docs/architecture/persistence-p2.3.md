# P2.3 — Repository boundary, first vertical slice

**Status:** Project repository slice merged in PR #11; project/task slices merged through PR #14 and hardened in PR #15. Milestone/knowledge/decision/evidence stores merged in PR #17.

## Delivered slice
- `IProjectRepository` in Application is a persistence port, independent of EF Core.
- `SqliteProjectRepository` maps a validated `SoftwareProject` to a database row on insert.
- Read methods return immutable `ProjectRecord` DTOs rather than EF tracked entities or incorrectly rehydrated domain aggregates.
- `ProjectBrainContextFactory` creates a new context per operation; the composition root must call `LocalDatabase.InitializeAsync` first.
- List queries use no-tracking projection, deterministic name+ID ordering, and a maximum page size of 200. Offset pagination is suitable for small local project catalogs; keyset pagination can be considered when profiling shows need.
- Database uniqueness and foreign key constraints remain enforced. Repository methods accept cancellation tokens.

## Boundaries and risks
- This document began as the first P2.3 slice. Project/task rehydration, revision updates and dependency transactions are merged; the project-content follow-up adds validated persistence for the remaining original schema records.
- Every persisted domain type now has an explicit validated reconstruction API. Stores never call `Create` when loading existing identity or timestamps.
- Development phase uses a dedicated Application port and one-to-one SQLite store with validated rehydration, independent revision conflicts, archived-project guards, and transactional activity events. See [development-phase persistence](persistence-p2.3-development-phase.md).
- Reads do not mutate or validate stored domain lifecycle; DTOs are read-only snapshots. Application services must enforce archived-project restrictions on future child writes.
- SQLite is single-writer; context-per-operation is not a substitute for optimistic concurrency, transaction handling or cross-process locks.
- CI integration tests use a migrated on-disk SQLite database; they verify add/read, stable bounded listing and duplicate-ID rejection.
- Do not expose direct file paths, raw SQL or database entities to UI. Do not claim user-facing CRUD is ready.

## Next slice
Application use cases, search, activity transactions, and recoverable child archival now exist. The next vertical is the user-facing desktop presentation. DevExpress WinForms 26.1.7 is installed and target-compatible, but the available Universal Trial does not authorize creating this application. DevExpress support confirmed on 2026-12-11 that no free student licence is offered; an authorized full licence or separate written authorization is required. Backend stores alone are not end-to-end acceptance.
