# Recoverable child-record archival

**Status:** Backend policy and persistence are implemented and verified with real SQLite tests. No DevExpress archive screen is claimed.

Milestones, tasks, knowledge entries, technical decisions, and evidence references use a non-destructive `ArchivedAtUtcTicks` marker. Active repositories exclude archived rows from load, list, text search, tag search, and dependency creation. `ProjectContentArchiveService` exposes archive, restore, and archived-content listing through an application-layer port.

Archive and restore require the owning project to exist and remain writable. Content IDs are always resolved together with the selected project ID, preventing cross-project mutation. Mutable rows increment their revision on both transitions, so an editor loaded before archival cannot overwrite a later restored record. Knowledge tags, task assignments, evidence links, and original timestamps remain stored.

Relationship guards provide a safe order:

1. Archive active evidence and remove dependency edges before archiving a task.
2. Archive every active assigned task before archiving its milestone.
3. Restore parents and children explicitly; no cascade silently changes archive state.

Each successful state change and its fixed, non-sensitive activity summary commit in one SQLite transaction. Repeating an already satisfied transition returns `false` and creates no event. The forward migration adds nullable archive timestamps and positive-value constraints; existing rows upgrade as active records.

Real-SQLite tests cover active filtering, restoration, tag preservation, revision conflicts, relationship ordering, project isolation, archived-project rejection, timeline events, and timestamp constraints. The verified suite contains 120 tests on 2026-12-05.
