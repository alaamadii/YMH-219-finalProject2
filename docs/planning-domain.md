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
- Task states: Planned, InProgress, Blocked, Completed, Verified. **Verified requires a prior Completed state**; no independent test evidence verification yet.
- Blocked requires a nonblank reason, removed on transition to another status.
- A milestone has Planned, InProgress, Completed status; completion is user-confirmed and **not automatically derived** from tasks.
- Optional due dates are stored in UTC. Update timestamps cannot go backwards.
- Graph is scoped to a single project, rejects unknown IDs, self-edges and cycles. Adding an existing edge is idempotent.
- `IsReady` is true only for Planned/InProgress tasks with all prerequisites Completed or Verified. It is **not** a full What's Next ranking engine.
- Invalid updates validate before modifying fields to avoid partial mutation.

## Intentional limitations and deferred work
- The domain graph is in-memory and validates persisted snapshots in O(V+E). Task dependency rows are persisted transactionally by the P2.3 SQLite store; application orchestration/UI remain future work.
- There is no project aggregate collection or enforced check that the referenced project exists in storage yet. `ProjectId` is a domain boundary identifier; database foreign keys will be added in P2.
- `Completed` and `Verified` represent explicit user transitions, not independent proof of tests. Evidence linkage and verification policy are deferred to P1.3/P4/P5.
- Task lifecycle is intentionally permissive for reopening; full transition matrix and archive policy will be reviewed with workflows in P1.4.
- No database migrations, CRUD services, AI integration, DevExpress UI, network access or team authorization.

## Acceptance tests
- Create valid project-scoped milestones and tasks; reject invalid names/IDs/enums.
- Reject cross-project assignments and dependency references.
- Reject cycles and self-dependencies.
- Verify blocked reason and Completed→Verified rule.
- Verify readiness changes when prerequisite status changes.
- Verify timestamp monotonicity and no partial update after invalid input.

## Verification evidence
Merged PR #6 supplied the initial CI evidence. Audit PR #15 passed CI with 71 total tests and was merged. The project-content persistence follow-up is locally verified with the expanded suite but still requires PR review.
