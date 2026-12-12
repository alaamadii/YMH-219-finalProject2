# Domain model — B1.1 Project aggregate

**Status:** Project aggregate merged in PR #4 and rehydration in PR #12; audited locally on the P0–P2 hardening branch.

## Intent
Represent one software project independently of Windows Forms, DevExpress, EF Core, network services or AI. A project is the ownership boundary for future tasks, knowledge, evidence, and exports.

## Model
```mermaid
classDiagram
  class SoftwareProject {
    +Guid Id
    +string Name
    +string Description
    +ProjectLifecycle Lifecycle
    +DateTimeOffset CreatedAtUtc
    +DateTimeOffset UpdatedAtUtc
    +Create(name, description, now)$
    +UpdateDetails(name, description, now)
    +ChangeLifecycle(next, now)
    +Restore(now)
  }
  class ProjectLifecycle {
    <<enumeration>>
    Planned
    Active
    OnHold
    Completed
    Archived
  }
  class ProjectDevelopmentPhaseState {
    +Guid ProjectId
    +ProjectDevelopmentPhase Phase
    +DateTimeOffset UpdatedAtUtc
    +ChangePhase(next, now)
  }
  class ProjectDevelopmentPhase {
    <<enumeration>>
    Unknown
    Requirements
    Design
    Implementation
    Testing
  }
  SoftwareProject --> ProjectLifecycle
  SoftwareProject "1" --> "1" ProjectDevelopmentPhaseState
  ProjectDevelopmentPhaseState --> ProjectDevelopmentPhase
```

## Invariants
- Project name is trimmed, nonblank and at most 120 characters.
- Description is trimmed and at most 2000 characters.
- Each project has a nonempty Guid identity assigned on creation.
- New projects begin in Planned state.
- Archived projects are read-only until explicitly restored; restore puts them OnHold to avoid falsely implying active development.
- Completed projects cannot jump directly to Planned.
- Timestamps are stored in UTC and must not go backwards.
- Invalid edits must not partially modify the aggregate.

## Important distinctions
`ProjectLifecycle` is the administrative lifecycle, not the software-development phase. `ProjectDevelopmentPhaseState` is a separate project-owned model. It starts at `Unknown`, advances one step through Requirements, Design, Implementation, and Testing, and permits one-step rework from Design, Implementation, or Testing. It cannot be inferred from lifecycle or task counts.

## P1.1 slice boundary and later repository status
This P1.1 slice originally excluded milestones, tasks, dependencies, evidence, persistence, and timeline behavior. Those later domain and backend slices now exist elsewhere in the repository; their presence does not enlarge P1.1 or make the desktop product accepted. The P1.4 phase model is intentionally domain-only here; persistence and application/UI exposure require a later scoped change.

## Verification
Unit tests cover project creation, validation, archive/restore, lifecycle changes, phase progression/rework, timestamps, and atomic invalid edits. Local tests pass; CI and owner merge evidence are still required before declaring repository acceptance.
