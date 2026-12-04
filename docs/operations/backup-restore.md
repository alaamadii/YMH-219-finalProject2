# Database backup and restore operations

**Status:** Core operation implemented and locally verified on `feat/complete-persistence-services`; PR/CI review and DevExpress recovery UI remain pending.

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
7. Validate the restored database again.

The five newest automatic pre-restore safety backups are retained. Manual backups are never pruned or overwritten. If validation fails before replacement, the active database remains unchanged.

## Verification and limitations

Real-SQLite tests demonstrate backup, post-backup modification, restore, state recovery, preservation of the modified state in the safety backup, corrupt-input rejection, unchanged active data after rejection, extension validation, and no-overwrite behavior. The full suite contains 93 passing tests locally on 2026-12-04.

The operation has no progress UI, user confirmation screen, Windows ACL editor, encryption-at-rest, disk-full fault injection, or clean-machine manual acceptance yet. Restore accepts only the exact current migration set; migration of older manual backups is deliberately deferred rather than performed implicitly during destructive recovery.
