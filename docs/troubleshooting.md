# Troubleshooting and known limitations

## Build or test cannot write `obj`

An interrupted `dotnet` process may hold build artifacts. Run `dotnet build-server shutdown`, then rerun the command. Do not delete source or reset Git history.

## `dotnet format` cannot find the runtime

Ensure `DOTNET_ROOT` points to the installed SDK/runtime directory (normally `C:\Program Files\dotnet`) and `dotnet --info` reports .NET 10.

## Migration or initialization fails

Preserve the active database and generated `.pre-migration-*.bak` file. Do not use `EnsureCreated`, edit migration history, or delete the database. Inspect the integrity result and migration error before retrying.

## Restore rejects a backup

Restore accepts a `.bak` file with valid SQLite integrity and the exact supported migration set. Corrupt, older-schema, reparse-point, and active-database paths are rejected before replacement.

If copying, validation, interruption, or replacement fails, the service removes partial temporary files. A failure after replacement triggers an atomic rollback to the pre-operation active database and revalidates it. If both restore and rollback fail, preserve the reported `pre-restore` safety backup and stop; do not retry destructively.

## OpenAI enhancement is unavailable

The offline draft remains usable. Missing credentials, approval, secret findings, authentication, rate limiting, timeout, cancellation, malformed output, and provider failures preserve the local draft. Never paste the key into logs or project content.

## Known limitations

- No runnable DevExpress UI or installer yet.
- Child records are recoverably archived and never hard-deleted; new onboarding exports use schema v2 and transfer normalized knowledge tags.
- No database/backup encryption.
- No automatic URL, commit, PR, or test verification.
- No team accounts, cloud sync, GitHub sync, telemetry, or autonomous coding.
- Dashboard progress is suppressed if its conservative 200-row task/milestone bound is reached.
- Onboarding schema v1 remains import-only compatibility and contains no knowledge tags. Both v1 and v2 exclude activity history and protected settings.
- Screenshots, clean-machine startup, manual Windows ACL faults, and full UI accessibility are unverified. Inaccessible-path and deterministic write/interruption faults are covered automatically.
