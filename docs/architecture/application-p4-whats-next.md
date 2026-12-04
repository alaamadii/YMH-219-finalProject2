# P4 deterministic What's Next planner

**Status:** Implemented and locally verified on `feat/complete-persistence-services`; PR/CI review and UI integration remain pending.

## Rules

`NextActionPlanner` uses only the selected project's persisted task snapshot and dependency edges. It performs no network or AI call. It validates project ownership, unique task IDs, enum values, known dependency endpoints, and an acyclic graph before producing suggestions.

Suggestions are ordered deterministically:

1. Continue ready work already in progress.
2. Resolve an explicit blocker; this is not presented as resuming the blocked task itself.
3. Start ready planned work.
4. Within each category: higher priority, then earlier due date, then title and stable identity.

Completed and Verified tasks are never suggested. Planned or In Progress work is suggested only when every prerequisite is Completed or Verified. Blocked tasks produce only `ResolveBlocker` actions containing the recorded reason. Every result explains its status, priority, and prerequisite basis.

The result is bounded to 1–50 actions. The task persistence port now exposes typed status/priority/revision values and bounded, project-scoped dependency snapshots so a later application query can assemble the planner input without exposing EF rows.

## Verification and limits

Tests cover category ordering, blocker wording, prerequisite readiness, exclusion of finished work, priority/due-date ordering, stable output across input order, mixed-project rejection, unknown dependency rejection, cycle rejection, bounds, and real-SQLite dependency reads. The full suite contains 83 passing tests locally on 2026-12-04.

This slice is the deterministic ranking engine, not a completed P4 UI. Planning mutation services, transition-policy finalization, dashboard integration, and manual acceptance remain pending.
