# P2.3 slice 4 — task rehydration and optimistic updates

**Status:** Draft, subject to CI and review.

- Domain `ProjectTask.Rehydrate` validates persisted IDs, enums, required fields, block reasons and UTC timestamp order while preserving original identity.
- `TaskAggregateStore.LoadAsync` is project-scoped and no-tracking.
- `SaveAsync` uses a transaction and conditional `ExecuteUpdateAsync` with the expected persisted timestamp. An affected-row count other than one is rejected as a stale or missing task.
- The parent project must exist and must not be archived.
- Database foreign keys reject milestone references to another project.
- Integration tests exercise a successful update and rejection of a stale writer.

## Remaining risks

Timestamp compare-and-swap is not a replacement for a dedicated integer revision counter. A revision migration and model snapshot parity review remain recommended before release. UI, conflict-resolution UX, milestone updates, task deletion and project-wide unit-of-work APIs are not implemented. EF Core SQLite translation and CI must be verified before merge. SQLite has one writer; no multi-user server performance claim is made.
