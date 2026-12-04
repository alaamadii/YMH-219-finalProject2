# Dashboard performance benchmark

**Measured:** 2026-12-04

**Status:** Local backend measurement, not a packaged-application or UI benchmark.

## Environment

- Windows 10.0.22631 x64
- 12th Gen Intel Core i5-12450H, 12 logical processors
- .NET SDK 10.0.402 / .NET runtime 10.0.13
- EF Core SQLite 10.0.14
- Release build; local temporary SQLite database

## Dataset and method

`ProjectDashboardServiceTests.Dashboard_RepresentativeDatasetLoadsBelowProvisionalThreeSecondTarget` creates one selected project with 150 tasks and 20 milestones. Task status and priority values are distributed across every defined state, including blocked tasks with reasons. The service performs project, task, milestone, dependency, and recent-activity reads and composes progress, blockers, actions, and last-update state.

Database creation and seeding are excluded. One warm-up call is made, then one complete service call is measured with `Stopwatch`. This is a representative MVP dataset below the service's conservative 200-row planning bound.

## Result

The measured warm service call completed in **11.01 ms**, below the provisional **3,000 ms** backend target. The complete test suite contained 114 passing tests in the same run.

This result applies only to this machine, dataset, build, and backend call. It does not establish cold-start, rendering, installer, antivirus, slow-disk, or clean-machine performance. A packaged DevExpress UI benchmark remains required before release acceptance.
