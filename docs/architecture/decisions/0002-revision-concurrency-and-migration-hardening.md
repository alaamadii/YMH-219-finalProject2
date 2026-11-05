# ADR 0002: Integer revisions and incremental migration hardening

- **Status:** Proposed on `audit/p0-p2-engineering-hardening`; pending CI and owner acceptance
- **Date:** 2026-11-05

## Context

PRs #12 and #14 used `UpdatedAtUtc` as an optimistic-concurrency token. Equal timestamps are valid domain data and filesystem/database timestamp precision cannot serve as a unique write version. The hand-authored initial migration also had no EF model snapshot, so future migration scaffolding could not safely compute an incremental diff.

## Decision

1. Add positive `Revision` columns to `projects` and `tasks`, defaulting existing valid rows to 1.
2. Load aggregates with their revision through `VersionedAggregate<T>`.
3. Save with one conditional update on `(Id, Revision)`, atomically setting `Revision + 1`; report a conflict when exactly one row is not updated.
4. Keep `UpdatedAtUtc` as domain/audit information, not a concurrency primitive.
5. Retain the applied initial migration unchanged. Add a generated model snapshot, pin `dotnet-ef`, and scaffold a new incremental migration.
6. Add database CHECK constraints for revision validity and domain text/state bounds. If legacy rows violate the new constraints, migration rolls back after the existing pre-migration backup is created.

## Consequences

- Equal-timestamp concurrent writers are reliably distinguished.
- Project updates avoid a preliminary read; task updates include the non-archived parent condition in the atomic update predicate.
- Callers must retain and supply the loaded revision and handle explicit conflicts.
- Existing valid databases upgrade without identity or content changes; malformed legacy data requires user-assisted repair or restoration from the generated backup.
- The initial migration's legacy nonstandard ID remains in history and must not be renamed. Future migrations use the retained snapshot and pinned tooling.
