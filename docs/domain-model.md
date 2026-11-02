# Domain model — B1.1 Project aggregate

**Status:** Proposed implementation in PR; requires CI and owner review. This document describes only the project aggregate added by B1.1.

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
  SoftwareProject --> ProjectLifecycle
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
ProjectLifecycle is a **project lifecycle**, not the current software development phase (requirements, design, implementation, testing). Phase and progress are future domain concepts, not inferred from this enum.

## Deferred
Milestones, ProjectTask, dependency graph, evidence, persistence mapping, rehydration by EF Core, event timeline and project ownership enforcement are **not implemented** here. EF Core mapping will need a deliberate constructor/property access design in B2.

## Verification
Unit tests cover creation, validation, archive/restore, state changes, timestamps and atomic invalid edits. CI results are required before declaring tests passing.
