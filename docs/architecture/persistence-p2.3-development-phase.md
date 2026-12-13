# P2.3 development-phase persistence

**Status:** Merged in PR #22 at `ba30825e6a8249bb7497f39930b2aeac77809bb4`. Application integration is in the current local feature branch.

## Boundary

`ProjectDevelopmentPhaseState` remains distinct from `ProjectLifecycle`. Persistence uses a one-to-one `project_development_phases` table rather than adding phase semantics to the project lifecycle column.

The table has:

- `ProjectId` as its primary key and a cascade foreign key to `projects`;
- `Phase` constrained to the defined `0..4` values;
- a UTC `UpdatedAtUtc` value;
- a positive optimistic-concurrency `Revision`.

New projects create an Unknown phase row transactionally with the project and its activity event. Existing databases are upgraded by two immutable forward migrations: one creates the schema and the next backfills one Unknown phase row per project using the project's recorded update timestamp. No applied migration is edited.

`IProjectDevelopmentPhaseStore` is the Application persistence port. `SqliteProjectDevelopmentPhaseStore` validates rehydration, rejects stale revisions, prevents writes to archived projects, and records successful phase updates in the activity timeline within the same transaction. Application commands, project read-model exposure, dashboard composition, and UI remain P3 work.

## TDD evidence

- RED checkpoint `120f3f0`: persistence and rehydration tests failed because no phase store or rehydration API existed.
- RED checkpoint `c9d9f9f`: schema, ownership, cascade, fresh initialization, and six-to-eight migration upgrade expectations failed against the old model.
- GREEN checkpoint `562e561`: the focused phase/schema/initialization target passed 38/38 and the complete repository suite passed 172/172.

Real-SQLite tests prove fresh Unknown creation, restart round-trip, sequential update persistence, stale-revision rejection without mutation, archived-project write rejection, activity recording, enum constraints, orphan rejection, cascade behavior, and data-preserving upgrade from the six-migration schema.
