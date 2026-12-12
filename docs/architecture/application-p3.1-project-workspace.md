# P3.1 project workspace application service

**Status:** Backend implementation merged in PR #17. No desktop UI is included.

## Use cases

`ProjectWorkspaceService` is the UI-independent boundary for:

- creating and reloading a project;
- retrieving a project or returning a typed not-found error;
- bounded project-name search with archived projects excluded by default;
- editing project details;
- changing lifecycle, archiving, and restoring;
- returning the next database revision after each successful mutation.

The service depends on Application interfaces. It has no EF Core, SQLite, WinForms, DevExpress, network, or filesystem dependency. A `TimeProvider` supplies timestamps so tests remain deterministic.

## Concurrency and errors

Every mutable request includes the revision shown to the caller. The service loads the aggregate, rejects an already-stale revision before mutation, and delegates the atomic compare-and-swap to Infrastructure. It never retries or merges silently. Missing projects produce `ProjectNotFoundException`; write conflicts remain `ProjectConcurrencyException` for later UI mapping.

Project search is limited to 200 rows per page and rejects search text longer than 120 characters. Archived projects require an explicit `includeArchived` request and remain recoverable rather than physically deleted.

## Verification and limitations

Real-SQLite tests cover create/search, archive visibility, restore after a new service/context instance, monotonic revisions, stale-writer rejection, missing projects, and input bounds. The full suite contains 79 passing tests locally on 2026-12-03.

This is the P3.1 application logic only. The project workspace service, P3.3 dashboard read model, activity, planning, and knowledge services exist in the backend. No WinForms project, composition root, P3 screens, or screenshots are implemented. DevExpress WinForms 26.1.7 and its local feed are installed and compatible with .NET 10, but the available Universal Trial does not authorize creating this application. DevExpress support confirmed on 2026-12-11 that no free student licence is offered, so an authorized full licence or separate written authorization is required. The development-phase domain model now exists, but its persistence and application exposure are not part of Phase 1; no F01/F02 end-to-end acceptance is claimed.
