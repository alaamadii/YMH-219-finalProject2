# P6 persisted activity timeline

**Status:** Backend model, forward-only migration, transactional event recording, and filtered reads are implemented and locally verified on `feat/complete-persistence-services`; timeline UI and PR/CI review remain pending.

## Truth model

An `ActivityEvent` is an immutable, project-owned fact recorded only when a new mutation commits. It contains a kind, related entity type and ID, origin, bounded summary, and UTC occurrence time. The related type/ID pair gives the presentation layer a project-scoped link target without a polymorphic foreign key.

The migration `20261204151534_AddActivityTimeline` creates `activity_events` with project cascade ownership, enum and summary constraints, and indexes for chronological and related-record queries. It does not backfill events for old rows. Existing projects therefore start with an empty timeline after upgrade instead of manufactured history.

Project, milestone, task, dependency, knowledge, decision, evidence, and onboarding-import writes add their activity row in the same SQLite transaction as the successful mutation. Optimistic-concurrency failures, archived-project rejections, duplicate dependencies, invalid imports, and rolled-back writes do not create events. An imported project receives one clearly labeled import event; source-package timestamps are not converted into fictional local activity.

## Query behavior

`IActivityEventStore` exposes bounded, newest-first project reads. Filters support kind, related entity type, origin, UTC range, and a bounded summary search. Every query begins with the selected project ID, and no cross-project results are returned.

SQLite cannot reliably order its `DateTimeOffset` text mapping. The persistence row therefore stores UTC ticks as an integer, while the domain exposes `DateTimeOffset` in UTC. This preserves chronological ordering and range filtering without leaking a storage concern into Domain or Application.

## Verification and limits

Real-SQLite tests cover rehydration validation, project isolation, restart persistence, related-record links, filters, stale-write rollback, schema constraints, import origin, forward migration, and the explicit absence of manufactured historical events. The full suite contains 109 passing tests locally on 2026-12-04.

The DevExpress timeline screen, navigation to related records, richer user-facing wording, and manual end-to-end acceptance remain pending. No F06 acceptance is claimed until that UI journey exists.
