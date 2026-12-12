# P2.1 — SQLite relational schema and EF Core mapping

**Status:** Merged in PR #9 and hardened in merged PR #15. A locally verified follow-up adds revision columns for milestone, knowledge, and decision aggregates.

## Decisions
- SQLite + EF Core 10, .NET 10. Local-first single-user app; **not** a multi-user server database.
- Separate mutable EF persistence records from validated Domain models. Do not expose rows as Domain entities; mapping and rehydration are P2.3.
- ProjectId is the ownership boundary. Child records reference a real project; optional task/milestone associations use composite (ProjectId, Id) foreign keys to prevent cross-project linking even if application validation is bypassed.
- Task dependency links use a composite primary key and two composite FKs. Database prevents self-links; domain graph must additionally reject multi-step cycles **inside a transaction**.
- CHECK constraints guard status ranges, bounded domain text, blocked-task consistency and positive aggregate revisions. The audit migration adds the constraints missing from the initial schema; malformed legacy rows cause migration rollback after a backup rather than silent normalization.
- Delete behavior: project deletion cascades to child rows; milestone and dependency relationships restrict certain deletes. **Physical project deletion must not be exposed to UI until retention/backup policy is decided.** Prefer archive.
- Indexes prioritize project-scoped status/due-date/updated queries; profile actual workload before claiming performance.
- DateTimeOffset remains provider-stored text. Current translated queries use equality or do not order on DateTimeOffset. Future chronological queries must be translation-tested and may require UTC ticks or normalized ISO storage through a reviewed migration.
- Secrets and API keys do not belong in this schema. Windows credential protection and user-approved AI disclosure remain future tasks.

## Data model
```mermaid
erDiagram
  PROJECTS ||--o{ MILESTONES : owns
  PROJECTS ||--o{ TASKS : owns
  PROJECTS ||--o{ KNOWLEDGE : owns
  PROJECTS ||--o{ DECISIONS : owns
  PROJECTS ||--o{ EVIDENCE : owns
  PROJECTS ||--|| PROJECT_DEVELOPMENT_PHASES : tracks
  MILESTONES o|--o{ TASKS : groups
  TASKS ||--o{ TASK_DEPENDENCIES : depends
  TASKS o|--o{ EVIDENCE : supports
```

## Testing
Tests run against **real SQLite in-memory connections** with FK enforcement; verify schema creation, orphan rejection, cross-project milestone rejection, invalid status rejection, self-dependency rejection. Do not substitute EF InMemory provider for relational integrity tests.

## Deferred
- P2.2 is implemented for versioned initialization and pre-migration backup; user-facing restore/retention remains deferred to P10.
- P2.3 now has local stores for every original schema record and the later development-phase domain state. Application exposure of phase and user-facing workflows remain later work.
- Performance benchmarks and concurrency/load tests before release.
- Evidence ownership FK, task cycle validation and project-scoped queries need end-to-end application-level verification.
- No user-facing database CRUD/UI is delivered by this PR.

## Operational caveat
SQLite supports many concurrent readers but has a single writer. It is suitable for the agreed local-first single-user MVP, **not** a shared multi-user service. Future team collaboration would require a separate server-backed architecture and migration plan.
