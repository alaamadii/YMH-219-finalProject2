# P4 planning application workflows

**Status:** Core milestone/task orchestration and recoverable archival are implemented and locally verified; DevExpress screens remain pending.

`PlanningWorkspaceService` is the UI-independent boundary for creating, reading, listing, and revision-safe editing of milestones and tasks. It also owns milestone assignment, task status transitions, blocking with a required reason, blocker resolution, completion, verification, reopening, and dependency changes. The service uses `TimeProvider`, cancellation tokens, typed not-found errors, and explicit optimistic-concurrency revisions; it never silently retries a stale update.

Reopening is explicit: only Completed or Verified tasks reopen, and they return to In Progress. Resolving a blocker is separate and also returns the task to In Progress while clearing its reason. Verification still requires Completed in the domain. Dependency cycles, self-links, duplicate links, archived projects, and cross-project assignments remain enforced by the existing domain and transactional SQLite stores.

Real-SQLite application tests cover assignments, status/revision progression, blocker resolution, Verified versus Completed, reopening, dependency idempotency, cycle rejection, project isolation, foreign milestone rejection, and stale revisions. The full suite contains 111 passing tests locally on 2026-12-04.

Milestones and tasks are never hard-deleted. Archiving hides them from active reads, increments revisions, and records a fixed transactional timeline event. A milestone requires its active tasks to be archived first. A task requires dependency edges to be removed and active evidence to be archived first; archived evidence remains linked and recoverable. F03/F04/F07 are not accepted without their DevExpress journeys.
