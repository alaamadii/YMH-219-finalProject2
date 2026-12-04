# P2.3 slice 4 — task rehydration and optimistic updates

**Status:** Timestamp implementation merged in PR #14; PR #15 revision hardening passed CI and was merged.

- Domain `ProjectTask.Rehydrate` validates persisted IDs, enums, required fields, block reasons and UTC timestamp order while preserving original identity.
- `TaskAggregateStore.LoadAsync` is project-scoped, no-tracking, and returns the aggregate with its positive database revision.
- `SaveAsync` uses one conditional `ExecuteUpdateAsync` with the expected revision and increments it atomically. An affected-row count other than one is mapped to an archived/missing-parent error or a dedicated task concurrency conflict.
- The update predicate requires the parent project to exist and not be archived, avoiding a read/write authorization gap.
- Database foreign keys reject milestone references to another project.
- Integration tests exercise a successful update and rejection of a stale writer.

## Remaining risks

UI conflict-resolution UX, task deletion and project-wide unit-of-work APIs are not implemented. Milestone updates are implemented in the locally verified project-content persistence follow-up. SQLite has one writer; no multi-user server performance claim is made. Revision translation, equal-timestamp conflicts, archived parents and missing tasks are covered by automated tests.
