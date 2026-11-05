# P2.3 slice 2 — validated rehydration and project concurrency

**Status:** Timestamp implementation merged in PR #12; replaced by revision concurrency in draft PR #15, whose CI passed. Owner review pending.

## Design
- `SoftwareProject.Rehydrate` is an explicit, validated domain factory. It preserves persisted ID, lifecycle, created and updated UTC timestamps; it rejects invalid IDs, enums, and reversed timestamps.
- `ProjectAggregateStore.LoadAsync` uses a no-tracking read and returns a validated aggregate with its positive database revision.
- `SaveAsync` performs one conditional update against that revision, increments it atomically, and returns the next revision. Timestamps remain domain/audit data and are no longer overloaded as concurrency tokens.
- Conflicts are surfaced as `ProjectConcurrencyException` so the caller must reload and reconcile; never silently overwrite the newer version.
- No raw SQL, no unbounded query, and a short-lived context per operation.

## Limitations and follow-ups
- Revision columns are introduced by `HardenPersistenceModel`, defaulting existing valid rows to revision 1. Same-timestamp writers are covered by regression tests.
- There is no UI, task repository, cross-aggregate transaction, retry policy, or automatic conflict merge in this slice.
- Archived project child-write restrictions must be enforced by upcoming application services.
- Tests cover rehydration, invalid persisted metadata, equal-timestamp stale writers, missing records, successful updates and revision increments against migrated SQLite.
