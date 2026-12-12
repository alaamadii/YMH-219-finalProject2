# P1.2 — Milestones, tasks and dependencies

**Status:** Domain model merged in PR #6; task persistence later merged through PR #14. No database/UI completeness is implied.

## Purpose
Represent delivery goals and project work with explicit project ownership, task priority, completion vs verification, blockers and dependency validation.

## Domain diagram
```mermaid
classDiagram
  class SoftwareProject {
    +Guid Id
  }
  class Milestone {
    +Guid Id
    +Guid ProjectId
    +string Title
    +MilestoneStatus Status
    +DateTimeOffset? DueAtUtc
    +ChangeStatus()
  }
  class ProjectTask {
    +Guid Id
    +Guid ProjectId
    +Guid? MilestoneId
    +string Title
    +TaskStatus Status
    +TaskPriority Priority
    +string? BlockReason
    +ChangeStatus()
    +AssignMilestone()
  }
  class ProjectTaskGraph {
    +Guid ProjectId
    +AddDependency()
    +RemoveDependency()
    +GetPrerequisites()
    +IsReady()
  }
  SoftwareProject "1" --> "*" Milestone
  SoftwareProject "1" --> "*" ProjectTask
  Milestone "0..1" --> "*" ProjectTask
  ProjectTaskGraph --> ProjectTask
```

## Rules and invariants
- All records have nonempty Guid identity and nonempty ProjectId; cross-project milestone assignment and graph edges are rejected.
- Titles are trimmed and bounded (milestones 120; tasks 160 characters). Descriptions are bounded (milestones 2000; tasks 4000).
- Status and priority enum values must be defined; invalid values are rejected.
- Task states: Planned, InProgress, Blocked, Completed, Verified. The enforced transitions are Planned→InProgress/Blocked, InProgress→Blocked/Completed, Blocked→InProgress, Completed→Verified/InProgress, and Verified→InProgress. Other status changes are rejected without mutation.
- Blocked requires a nonblank reason, removed on transition to another status.
- A milestone has Planned, InProgress, Completed status; completion is user-confirmed and **not automatically derived** from tasks.
- Optional due dates are stored in UTC. Update timestamps cannot go backwards.
- Graph is scoped to a single project, rejects unknown IDs, self-edges and cycles. Adding an existing edge is idempotent.
- `IsReady` is true only for Planned/InProgress tasks with all prerequisites Completed or Verified. It is **not** a full What's Next ranking engine.
- Invalid updates validate before modifying fields to avoid partial mutation.

## P1.2 slice boundary and later repository status
- The domain graph is in-memory and validates persisted snapshots in O(V+E). Task dependency rows and project ownership checks are now implemented in later persistence/application slices; the DevExpress UI remains absent.
- Within the domain, `ProjectId` is an ownership identifier rather than proof that a stored project exists. Later database foreign keys and write guards enforce that boundary.
- `Completed` and `Verified` represent explicit user transitions, not independent proof of tests. Evidence linkage and verification policy are deferred to P1.3/P4/P5.
- Completed and Verified tasks may be reopened only to InProgress. Same-state changes are no-ops, except a blocked task may update its reason with a valid monotonic timestamp.
- Database migrations, CRUD services, prompt/onboarding/recovery backends, and activity persistence now exist as later slices. No DevExpress UI, network-backed evidence validation, or team authorization is supplied by P1.2.

## Acceptance tests
- Create valid project-scoped milestones and tasks; reject invalid names/IDs/enums.
- Reject cross-project assignments and dependency references.
- Reject cycles and self-dependencies.
- Verify every approved and rejected task-status edge, blocked-reason handling, atomic rejection, and Completed→Verified semantics.
- Verify readiness changes when prerequisite status changes.
- Verify timestamp monotonicity and no partial update after invalid input.

## Verification evidence
Merged PR #6 supplied the initial CI evidence. Audit PR #15 passed CI with 71 total tests and was merged. The exhaustive transition matrix is verified locally by table-driven tests on the current branch; current CI and owner merge evidence remain pending.
