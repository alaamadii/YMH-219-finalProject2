# P3.3 offline project dashboard read model

**Status:** UI-independent dashboard composition merged in PR #17; DevExpress presentation and manual UI acceptance remain blocked pending authorization for project development.

`ProjectDashboardService` composes one selected project's persisted project record, exact task progress, milestone counts, blockers, deterministic next actions, recent immutable activity, and last-update time. It makes no AI or network call. Completed and Verified remain separate counts, blockers retain their recorded reasons, and every source query is project-scoped.

Project, milestone, task, dependency, and activity reads run concurrently through independent short-lived EF contexts. Input limits are validated. The dashboard reads at most 200 tasks and 200 milestones; when either bound is reached, it marks planning data incomplete, suppresses progress and next-action claims, and provides an explicit reason instead of showing a misleading partial percentage. Empty projects expose zero tasks with unknown percentages rather than fake completion.

Real-SQLite tests cover project isolation, progress semantics, blockers, deterministic actions, recent activity, empty states, missing projects, bounds, and a representative warm-query benchmark. See the [benchmark report](../performance/dashboard-benchmark.md). No F02 end-to-end acceptance is claimed until the DevExpress dashboard displays and manually verifies these states.

DevExpress WinForms 26.1.7 is installed and targets .NET 10, but the available Universal Trial does not authorize creating this application under the DevExpress EULA. DevExpress support confirmed on 2026-12-11 that no free student licence is offered; an authorized full licence or separate written authorization is required. The domain development-phase model now exists, but it is not yet persisted or exposed by the dashboard application contract; phase must remain explicitly unknown until that later integration is implemented.
