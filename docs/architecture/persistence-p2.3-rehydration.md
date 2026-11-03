# P2.3 slice 2 — validated rehydration and project concurrency

**Status:** Draft PR. Review and green CI required.

## Design
- `SoftwareProject.Rehydrate` is an explicit, validated domain factory. It preserves persisted ID, lifecycle, created and updated UTC timestamps; it rejects invalid IDs, enums, and reversed timestamps.
- `ProjectAggregateStore.LoadAsync` uses no-tracking reads and reconstructs the domain aggregate rather than creating a new identity.
- `SaveAsync` requires the original `UpdatedAtUtc` value as a compare-and-swap token, refuses non-advancing updates, checks a loaded row, and uses EF's concurrency token in the UPDATE WHERE clause.
- Conflicts are surfaced as `ProjectConcurrencyException` so the caller must reload and reconcile; never silently overwrite the newer version.
- No raw SQL, no unbounded query, and a short-lived context per operation.

## Limitations and follow-ups
- Timestamp tokens rely on precise UTC timestamps and monotonically advancing updates. A **dedicated integer revision** is preferable for robust cross-process concurrency and should be introduced with a reviewed schema migration before release.
- The EF model configuration changes concurrency metadata, not database columns; no migration is required for this metadata-only change.
- There is no UI, task repository, cross-aggregate transaction, retry policy, or automatic conflict merge in this slice.
- Archived project child-write restrictions must be enforced by upcoming application services.
- Tests cover rehydration, invalid persisted metadata, successful update and stale-writer rejection against migrated SQLite.
