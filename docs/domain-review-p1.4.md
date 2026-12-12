# P1.4 — Domain review and deterministic progress

**Status:** Phase 1 is complete and merged. Deterministic progress was merged in PR #8; the approved development-phase model and exhaustive task-transition policy were merged in [PR #21](https://github.com/alaamadii/theProbrain/pull/21) as `96e81c0059236d7e400ea156dc9ab91afb9c4218`, with a successful verification check.

## Local Phase 1 verification — 2026-12-12

The Phase 1-focused test selection passed **76/76** locally in Release configuration. It covers `SoftwareProjectTests`, `ProjectDevelopmentPhaseTests`, `PlanningDomainTests`, `KnowledgeDomainTests`, and `ProjectProgressTests`. The complete repository suite passed **164/164** at that checkpoint. Full-suite coverage measured with Microsoft `dotnet-coverage` was **94.59% lines / 78.26% branches** overall and **95.48% lines / 82.93% branches** for `ProjectBrain.Domain`. The Cobertura reports were written to the system temporary directory, not committed. PR #21 subsequently passed the repository verification check and was owner-merged.

| Requirement area | Result | Evidence |
| --- | --- | --- |
| P1.1 project aggregate | Pass | Identity, validation, lifecycle, archive/restore, timestamps, and atomic invalid edits are implemented and tested. |
| P1.2 planning entities and graph | Pass | Ownership, blockers, Completed/Verified distinction, the exhaustive allowed/rejected transition matrix, cycles, and readiness are tested. |
| P1.3 knowledge/decision/evidence/activity vocabulary | Pass | Project-scoped validated domain types exist; evidence remains explicitly user-supplied rather than independently verified. |
| P1.4 phase, progress and ownership | Pass | Development phase is separate from lifecycle, starts Unknown, advances sequentially, permits one-step rework, and rejects skipped/unapproved transitions atomically. Deterministic progress and ownership checks pass. |

No EF Core mapping, migration, application-service, or UI change was added by Phase 1. A later P2 branch now implements persistence; application/dashboard exposure remains P3 work.

## TDD evidence

- Task-policy RED: 9 newly prohibited transitions were accepted by the old implementation. Checkpoint `71c6080` records the table-driven reproducer.
- Task-policy GREEN: the same planning target passed 34/34 after enforcing the matrix. Checkpoint `f448f50` records the minimal domain change.
- Development-phase RED: the test target failed to compile because the approved phase types did not exist. Checkpoint `101f277` records the specification.
- Development-phase GREEN: the phase target passed 13/13 after the domain-only model was added. Checkpoint `0e01e84` records the implementation.
- Regression fixtures were updated to use legal paths in checkpoint `7dedfe9`; the complete suite then passed 164/164.

## Review of existing domain
- `SoftwareProject` is the lifecycle boundary (Planned/Active/OnHold/Completed/Archived); it does **not** describe the software delivery phase.
- `ProjectDevelopmentPhaseState` is project-owned and separate from lifecycle. It starts Unknown and tracks its own monotonic update timestamp.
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
- **Milestones and phase:** milestones are deliberately excluded from the task denominator, and development phase does not weight task-count progress. Any future weighting requires a separate approved policy.

## Development phase diagram
```mermaid
stateDiagram-v2
  [*] --> Unknown
  Unknown --> Requirements
  Requirements --> Design
  Design --> Requirements: rework
  Design --> Implementation
  Implementation --> Design: rework
  Implementation --> Testing
  Testing --> Implementation: rework
```
Skipped forward phases, returning from Requirements to Unknown, and rework by more than one step are rejected without mutation.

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
This is the enforced exhaustive transition matrix. Any edge not shown is rejected without changing status, blocker reason, or update timestamp. Same-state calls are no-ops, except a Blocked task may update its reason.

## Domain relationships
```mermaid
classDiagram
  SoftwareProject "1" --> "*" Milestone
  SoftwareProject "1" --> "*" ProjectTask
  SoftwareProject "1" --> "*" KnowledgeEntry
  SoftwareProject "1" --> "*" TechnicalDecision
  SoftwareProject "1" --> "*" EvidenceReference
  SoftwareProject "1" --> "1" ProjectDevelopmentPhaseState
  Milestone "0..1" --> "*" ProjectTask
  ProjectTaskGraph --> ProjectTask
  ProjectProgressCalculator ..> ProjectTask
  ProjectProgressCalculator --> ProjectProgress
```

## Later-phase decisions / risks
1. Whether verification must require attached evidence and whether to introduce a separate verification record (P4/P5).
2. Development-phase persistence is implemented in P2; application/dashboard exposure remains P3 work, so the current UI-independent dashboard must continue to report phase as unknown.
3. Whether development phase affects progress weighting; current task-count progress remains deliberately independent.
4. Persisted snapshot consistency and source freshness (P2/P6).

## Acceptance
- No task data: percentages absent.
- Mixed statuses: completed and verified percentages differ correctly.
- Reopened work reduces completion.
- Cross-project or duplicate tasks rejected.
- Approved task and phase transitions succeed; unapproved transitions are rejected atomically.
- Phase 1 implementation, CI verification, and owner merge are complete in PR #21.
