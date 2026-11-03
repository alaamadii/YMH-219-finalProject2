# P2.1 — SQLite relational schema and EF Core mapping

**Status:** Draft PR; verify GitHub CI and review before merging.

## Decisions
- SQLite + EF Core 10, .NET 10. Local-first single-user app; **not** a multi-user server database.
- Separate mutable EF persistence records from validated Domain models. Do not expose rows as Domain entities; mapping and rehydration are P2.3.
- ProjectId is the ownership boundary. Child records reference a real project; optional task/milestone associations use composite (ProjectId, Id) foreign keys to prevent cross-project linking even if application validation is bypassed.
- Task dependency links use a composite primary key and two composite FKs. Database prevents self-links; domain graph must additionally reject multi-step cycles **inside a transaction**.
- CHECK constraints guard status ranges, key title bounds and blocked-task reasons. EF length configuration alone does not reliably enforce SQLite string length; additional DB CHECKs for all fields should be considered before release.
- Delete behavior: project deletion cascades to child rows; milestone and dependency relationships restrict certain deletes. **Physical project deletion must not be exposed to UI until retention/backup policy is decided.** Prefer archive.
- Indexes prioritize project-scoped status/due-date/updated queries; profile actual workload before claiming performance.
- DateTimeOffset stored by provider; avoid unsupported SQLite date arithmetic/order queries. Future mapping may use UTC ticks or ISO UTC storage with migration.
- Secrets and API keys do not belong in this schema. Windows credential protection and user-approved AI disclosure remain future tasks.

## Data model
```mermaid
erDiagram
  PROJECTS ||--o{ MILESTONES : owns
  PROJECTS ||--o{ TASKS : owns
  PROJECTS ||--o{ KNOWLEDGE : owns
  PROJECTS ||--o{ DECISIONS : owns
  PROJECTS ||--o{ EVIDENCE : owns
  MILESTONES o|--o{ TASKS : groups
  TASKS ||--o{ TASK_DEPENDENCIES : depends
  TASKS o|--o{ EVIDENCE : supports
```

## Testing
Tests run against **real SQLite in-memory connections** with FK enforcement; verify schema creation, orphan rejection, cross-project milestone rejection, invalid status rejection, self-dependency rejection. Do not substitute EF InMemory provider for relational integrity tests.

## Deferred
- P2.2: versioned migrations, database location, connection settings, startup initialization, backup policy and WAL/busy-timeout testing.
- P2.3: repository interfaces, explicit Domain mapping, rehydration, transaction boundaries and full integration tests.
- Performance benchmarks and concurrency/load tests before release.
- Evidence ownership FK, task cycle validation and project-scoped queries need end-to-end application-level verification.
- No user-facing database CRUD/UI is delivered by this PR.

## Operational caveat
SQLite supports many concurrent readers but has a single writer. It is suitable for the agreed local-first single-user MVP, **not** a shared multi-user service. Future team collaboration would require a separate server-backed architecture and migration plan.
