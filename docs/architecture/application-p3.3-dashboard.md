# P3.3 offline project dashboard read model

**Status:** UI-independent dashboard composition is implemented and locally verified on `feat/complete-persistence-services`; DevExpress presentation and manual UI acceptance remain blocked.

`ProjectDashboardService` composes one selected project's persisted project record, exact task progress, milestone counts, blockers, deterministic next actions, recent immutable activity, and last-update time. It makes no AI or network call. Completed and Verified remain separate counts, blockers retain their recorded reasons, and every source query is project-scoped.

Project, milestone, task, dependency, and activity reads run concurrently through independent short-lived EF contexts. Input limits are validated. The dashboard reads at most 200 tasks and 200 milestones; when either bound is reached, it marks planning data incomplete, suppresses progress and next-action claims, and provides an explicit reason instead of showing a misleading partial percentage. Empty projects expose zero tasks with unknown percentages rather than fake completion.

Real-SQLite tests cover project isolation, progress semantics, blockers, deterministic actions, recent activity, empty states, missing projects, bounds, and a representative warm-query benchmark. See the [benchmark report](../performance/dashboard-benchmark.md). No F02 end-to-end acceptance is claimed until the DevExpress dashboard displays and manually verifies these states.
