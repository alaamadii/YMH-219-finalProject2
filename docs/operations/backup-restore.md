# Database backup and restore operations

**Status:** Core operation merged in PR #17; DevExpress recovery UI remains pending.

## Backup behavior

`LocalDatabaseRecoveryService` creates a SQLite online backup of committed database state, including data that may currently reside in WAL. The caller chooses a new `.bak` path. Existing files are never overwritten. The service serializes against initialization and restore operations with the same bounded per-database lock, then validates `PRAGMA quick_check` and the exact supported migration set before reporting success.

Backup files contain the same sensitive project information as the active database. They are not encrypted by this feature and must be stored with appropriate Windows filesystem permissions. A successful backup result includes its absolute path, timestamp, and size.

## Restore behavior

Restore follows this order:

1. Resolve the absolute `.bak` path and reject the active database itself, missing files, and reparse-point sources.
2. Validate SQLite integrity and require the current supported migration set before changing active data.
3. Acquire the per-database operation lock.
4. Create and validate an online `pre-restore` safety backup of the current database.
5. Copy and validate the requested backup into a same-directory temporary database.
6. Checkpoint WAL, clear connection pools and sidecars, then atomically replace the active database file.
7. Validate the restored database again while retaining an atomic rollback copy of the old active file.
8. Remove the rollback copy only after validation succeeds. Any failure after replacement atomically restores and revalidates the old active database.

The five newest automatic pre-restore safety backups are retained. Manual backups are never pruned or overwritten. Retention cleanup is best-effort so a cleanup permission error cannot turn a successfully committed restore into a reported restore failure. Failed attempts remove partial temporary files and their SQLite sidecars.

## Verification and limitations

Real-SQLite tests demonstrate backup, post-backup modification, restore, multi-project state recovery, safety-backup preservation, corrupt-input rejection, unchanged active data after rejection, extension validation, no-overwrite behavior, lock cancellation, bounded retention, inaccessible destinations, simulated disk-full/write failure, interrupted initialization and pre-replacement work, and automatic rollback after replacement. The full suite contains 131 passing tests locally on 2026-12-05.

The operation has no progress UI, user confirmation screen, Windows ACL editor, encryption-at-rest, or clean-machine/manual ACL acceptance yet. Disk-full and interruption behavior is verified through a narrow internal deterministic fault seam; this is not a substitute for final clean-machine hardware and OS testing. Restore accepts only the exact current migration set; migration of older manual backups is deliberately deferred rather than performed implicitly during destructive recovery.
