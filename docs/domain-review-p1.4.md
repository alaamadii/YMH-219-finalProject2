# P1.4 — Domain review and deterministic progress

**Status:** Merged in PR #8 and re-audited locally on the P0–P2 hardening branch.

## Review of existing domain
- `SoftwareProject` is the lifecycle boundary (Planned/Active/OnHold/Completed/Archived); it does **not** describe the software delivery phase.
- `Milestone` has explicit status and is **not** automatically completed when its tasks complete.
- `ProjectTask` has five states: Planned, InProgress, Blocked, Completed, Verified. Blocked requires a reason; Verified can only follow Completed. Reopening a task from Completed or Verified is currently allowed; reopening resets the status and therefore reduces computed progress.
- `ProjectTaskGraph` enforces project scope and acyclic dependencies. A prerequisite in Completed or Verified satisfies readiness; this is **not** evidence verification.
- `KnowledgeEntry`, `TechnicalDecision`, and `EvidenceReference` are separate project-scoped records. EvidenceReference is user-entered and does not prove external tests succeeded.
- Project/task existence, archived-project write prevention for child entities, persistence and transaction boundaries remain application/infrastructure responsibilities in later phases.

## Progress rules (implemented)
- **Denominator:** number of distinct tasks in the supplied project-scoped snapshot; no milestone weighting, no inferred work estimates.
- **Completion:** (Completed + Verified) / Total × 100.
- **Verification:** Verified / Total × 100. A Verified status represents a user action, **not independently checked evidence**.
- **Outstanding:** Planned + InProgress + Blocked.
- **Empty project:** percentages are `null` (unknown/not applicable), not 0% or 100%.
- **No stale assumptions:** calculator consumes the supplied snapshot, enumerates it once, and rejects duplicate IDs or mixed projects. A caller must provide the complete project snapshot; the calculator cannot detect missing tasks.
- **No AI:** results are deterministic and offline.
- **Rounding:** percentages are rounded to two decimal places.
- **Milestones:** deliberately excluded from the task denominator; milestone-specific metrics and development phases will be designed separately.

## Task state diagram
```mermaid
stateDiagram-v2
  [*] --> Planned
  Planned --> InProgress
  Planned --> Blocked
  InProgress --> Blocked
  InProgress --> Completed
  Blocked --> InProgress
  Completed --> Verified
  Completed --> InProgress: reopen
  Verified --> InProgress: reopen
```
This diagram shows common user journeys, **not an enforced exhaustive transition matrix**. Existing `ChangeStatus` allows other transitions (except Verified without immediately preceding Completed), and this remains a deliberate open policy question for the P4 workflow.

## Domain relationships
```mermaid
classDiagram
  SoftwareProject "1" --> "*" Milestone
  SoftwareProject "1" --> "*" ProjectTask
  SoftwareProject "1" --> "*" KnowledgeEntry
  SoftwareProject "1" --> "*" TechnicalDecision
  SoftwareProject "1" --> "*" EvidenceReference
  Milestone "0..1" --> "*" ProjectTask
  ProjectTaskGraph --> ProjectTask
  ProjectProgressCalculator ..> ProjectTask
  ProjectProgressCalculator --> ProjectProgress
```

## Deferred decisions / risks
1. Whether verification must require attached evidence and whether to introduce a separate verification record (P4/P5).
2. Enforced task transition matrix, blocked-task reopening, and whether archived projects may mutate children (P4).
3. Development-phase representation and progress weighting (P4).
4. EF Core materialization/identity preservation and relationship constraints (P2).
5. Persisted snapshot consistency and source freshness (P2/P6).

## Acceptance
- No task data: percentages absent.
- Mixed statuses: completed and verified percentages differ correctly.
- Reopened work reduces completion.
- Cross-project or duplicate tasks rejected.
- CI must pass before claiming tests verified.
