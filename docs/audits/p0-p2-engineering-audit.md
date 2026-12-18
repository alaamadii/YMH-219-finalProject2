# P0–P2 comprehensive engineering audit

Audit date: 2026-11-05

Repository baseline: `main` / `origin/main` at `ba1808d7702039ffcf587d9f2430dcd9c7608c08`

Baseline merge: PR #14, `feat/persistence-task-rehydration-updates`

Audit branch: `audit/p0-p2-engineering-hardening`

**Post-audit status:** PR #15 was subsequently merged into `main` as `53a6589`. The inventory below remains the dated P0–P2 audit snapshot; later project-content persistence is documented separately.

## Executive summary

The repository has a sound layered backend foundation and truthful domain semantics, but the baseline was not production-ready. It built and all 58 baseline tests passed, while the same build emitted 16 warnings: 15 known-vulnerability warnings and one compiler warning. Persistence was intentionally partial, optimistic concurrency still used timestamps, the initial migration had no model snapshot, several SQLite text/state bounds were unenforced, startup was not serialized, and top-level documentation materially understated the merged implementation.

The audit branch upgrades the vulnerable EF dependency graph, adds enforced quality/security gates, introduces an incremental hardening migration and model snapshot, replaces timestamp concurrency with integer revisions, strengthens database constraints, serializes initialization across processes, preserves/unlocks corrupt databases on failure, changes bulk graph reconstruction from quadratic to linear validation, and expands realistic SQLite/domain regression coverage.

Latest evidence on the branch: Release build succeeds with zero warnings/errors; 71/71 tests pass; migration model parity reports no pending changes; NuGet audit reports no vulnerable direct or transitive packages. Draft PR #15 CI run 41981761524 passed every workflow step.

## Audit method and history review

- Verified a clean clone, fetched `origin`, and confirmed local/remote `main` both referenced PR #14 merge `ba1808d`.
- Inspected merged PR metadata/scopes for PRs #1–#14 and historical Actions runs. The baseline `main` run `41977575209` completed successfully.
- Read the README, product scope, delivery plan, PR roadmap, acceptance matrix, architecture, ADRs, security baseline, domain/persistence documents, all projects, source files, tests, migration, and CI workflow.
- Searched tracked files/history for local databases and common secret patterns; no committed credential or database artifact was found. The credential-looking URL is an intentional negative test.
- Ran baseline and post-change .NET, SQLite, EF tooling, formatting, dependency and test checks. No destructive operation was performed on user data; all database tests use isolated temporary paths or in-memory SQLite.

## Current implementation inventory

| Layer | Verified implementation | Important boundary |
| --- | --- | --- |
| Domain | Project lifecycle; milestones/tasks/statuses; dependency graph; knowledge/decisions/evidence references; deterministic progress | Development phase and final workflow transition policy remain deferred |
| Application | Project repository contract/read model; task snapshot; versioned aggregate and concurrency exception contracts | No complete use-case/service layer; missing milestone/knowledge/decision/evidence ports |
| Infrastructure | EF model; two migrations; local initialization/backups; project/task repositories; rehydration; revisions; dependency CTE | No restore workflow or complete repository set |
| Desktop UI | None | DevExpress/WinForms work starts in P3 |
| Tests | Domain unit tests and real-SQLite schema/migration/repository/concurrency/transaction tests | No UI or end-to-end product journey exists |

## Phase-by-phase assessment

| Phase | Status | Evidence | Remaining work |
| --- | --- | --- | --- |
| P0 | Partial, hardened locally | Layered .NET 10 solution; CI; PR template; analyzer/format/migration/audit gates | Verify DevExpress environment; obtain audit PR CI and owner review |
| P1.1 | Implemented and verified | Project identity, validation, lifecycle/archive/restore, rehydration and unit/integration tests | Application CRUD/search UI is P3 |
| P1.2 | Implemented and verified at domain level | Task/milestone invariants; project ownership; blocked/completed/verified semantics; graph tests including 10,000 nodes | Final task transition policy and milestone persistence/application workflows |
| P1.3 | Implemented and verified at domain level | Knowledge/decision/evidence validation; safe HTTP(S) reference policy; schema ownership constraints | CRUD/search/rehydration repositories and evidence verification policy |
| P1.4 | Implemented for the count policy at audit time; later completed | Empty/mixed/reopened/duplicate/cross-project progress tests; phase-transition tests added later | Development phase was deferred at audit time; domain/persistence merged in PRs #21/#22, application and dashboard integration completed locally in the backend completion branch; UI remains later work |
| P2.1 | Implemented and hardened locally | PK/FK/composite ownership, indexes, enums/text/state/revision CHECKs, real SQLite tests | Profile indexes against future UI workload; DateTimeOffset guardrail remains |
| P2.2 | Implemented subset and hardened locally | Fresh/upgrade migrations, snapshot parity, app-data path, FK/WAL/timeouts, startup lock, integrity check, online backup, corruption/rollback tests | Restore/retention/ACL/encryption and disk-full/permission tests in P10 |
| P2.3 | Partial | Project/task insert/read/update; validated rehydration; revision conflicts; bounded queries; atomic dependency writes | Milestone/knowledge/decision/evidence stores and multi-entity application transactions |
| PR #14 | Verified and superseded by hardening | Task rehydration remains; timestamp CAS replaced by revision CAS; same-timestamp tests pass | Conflict-resolution UX belongs to later application/UI work |

## Domain and architecture findings

Project, task, knowledge and progress models preserve identity, normalize new timestamps to UTC, reject malformed persisted UTC metadata during rehydration, validate before mutation, and distinguish Completed from Verified. Archived project editing is blocked in the project aggregate, while task persistence blocks child inserts/updates/dependency mutations. The permissive task transition policy is explicitly documented and was not silently changed.

Dependency edits use iterative reachability in O(V+E). Persisted graph reconstruction previously repeated that traversal per edge; it now loads edges once and uses Kahn cycle validation in O(V+E), avoiding recursion and quadratic long-chain behavior. A 10,000-task chain and corrupt cyclic snapshot are covered. Progress remains the approved unweighted count policy: Completed + Verified divided by total tasks, with null percentages for an empty project.

Layer direction remains correct: Domain has no project dependency; Application references Domain; Infrastructure references Application and Domain. Infrastructure records do not leak into Domain. The main architectural gap is the absence of application services and persistence ports beyond the current project/task slices.

## Security assessment

No hardcoded API key, token, password, private key or tracked database/backup was found. Raw dependency SQL uses EF interpolation for values and static reviewed identifiers. Composite foreign keys prevent cross-project milestone, dependency and evidence associations. Domain URL validation rejects relative/file/javascript URLs and embedded credentials; references are not fetched by current code.

Baseline dependencies included known high-severity advisories. Updating EF Core Sqlite/Design from 10.0.0 to 10.0.14 removed the vulnerable transitive packages. NuGet advisory warnings now fail restore/build and CI runs an explicit transitive audit. Official CI actions are pinned to reviewed immutable SHAs and permissions are read-only.

Local data remains unencrypted and accessible to Windows principals with filesystem access. Pre-migration backups contain the same sensitive content as the database. Protected credential storage, AI disclosure/consent, import/export path validation and log redaction are requirements only because those features do not exist yet; no network/AI implementation was added by this audit.

## Database, migration and concurrency assessment

The relational design correctly uses project ownership FKs and composite keys, with bounded project/task listing and no-tracking projections. Current queries avoid unsupported DateTimeOffset ordering; equality predicates used by the old concurrency implementation translated, but revisions now remove that dependency. Future chronological queries still require real-SQLite translation tests.

The original migration remains untouched in history. A retained EF snapshot and pinned tool enable incremental migration generation. `HardenPersistenceModel` adds revision columns and stronger constraints. Fresh initialization and v1 upgrade both pass. Existing valid data and identity are preserved, and a pre-migration backup contains the original row. Malformed legacy rows cause the hardening migration to roll back; the source and backup remain readable.

Project and task updates now use positive integer revisions. Conditional updates affect exactly one row and increment the revision atomically; stale/missing writers get explicit conflicts. Task updates include the non-archived parent condition in the update predicate. Equal domain timestamps no longer undermine conflict detection.

Initialization uses a unique per-database lock file with a bounded wait, quick integrity check, backup-before-migration, EF transaction semantics, WAL, configured 30-second connection/command timeouts, and failed-pool clearing. Eight concurrent callers are tested. The implemented backup is not a substitute for the missing restore/retention product workflow.

## Performance assessment

- Project/task lists are bounded to 200 rows, deterministically ordered, projected and no-tracking.
- Project revision saves avoid a preliminary read; task saves use one conditional update and only query parent state on failure.
- Dependency insertion remains one atomic recursive-CTE statement with supporting composite indexes. A 2,000-edge chain and concurrent opposing inserts pass.
- Bulk graph rehydration is O(V+E); incremental dependency insertion is O(V+E) worst case.
- No dashboard/UI exists, so no three-second user-facing benchmark or UI-thread claim is made. Offset pagination is acceptable for the bounded local project catalog but should be profiled before scaling assumptions.

## Test and quality results

### Baseline

| Check | Result |
| --- | --- |
| SDK | .NET SDK 10.0.402; runtime 10.0.13; Windows 10.0.22631 x64 |
| Restore | Succeeded with known-vulnerability warnings |
| Release build | Succeeded, 16 warnings, 0 errors |
| Tests | 58 passed, 0 failed, 0 skipped |
| NuGet audit | Vulnerable transitive SQLite and cryptography packages reported |
| Baseline GitHub Actions | `main` run 41977575209 succeeded |

### Audit branch local verification

| Check | Result |
| --- | --- |
| Restore | Succeeded; advisory warnings configured as errors |
| Release build | Succeeded, 0 warnings, 0 errors |
| Tests | 71 passed, 0 failed, 0 skipped |
| Formatting | `dotnet format --verify-no-changes` passes after standard formatting |
| Migration parity | No model changes since the last migration |
| NuGet audit | No vulnerable packages in any project |
| GitHub Actions | Draft PR #15 run 41981761524 passed in 2m02s |

The suite now covers domain validation/transitions/progress, large and corrupt graphs, schema constraints, ownership FKs, v1 migration upgrade, backup contents, malformed migration rollback, corrupt database preservation, concurrent initialization, revision conflicts, archived/missing records, concurrent dependency writes and long recursive CTE traversal.

## Resolved issues

- PBL-AUD-001 through PBL-AUD-008 were implemented by PR #15, passed CI, and are merged.
- The compiler warning in `ProjectAggregateStore` was eliminated by the atomic revision update design.
- Documentation now distinguishes merged backend slices from complete user-facing product capabilities.

## Remaining risks and recommended next steps

1. Finish P2.3 in focused PRs: milestone persistence first, then knowledge/decision/evidence ports and application services (PBL-AUD-009).
2. Build and verify backup restore, retention, Windows permission/error paths and recovery UX in P10 (PBL-AUD-010).
3. Preserve the legacy initial migration ID; use the snapshot for future forward-only changes (PBL-AUD-011).
4. Translation-test future DateTimeOffset chronological queries and introduce a new storage representation only with migration evidence (PBL-AUD-012).
5. Begin P3 only after this hardening PR is green and reviewed: verify DevExpress licensing/environment, then implement project application services and a minimal responsive desktop vertical. Establish UI/dashboard performance datasets with P3/P4 rather than claiming backend tests prove user responsiveness (PBL-AUD-013).

See [the detailed findings register](p0-p2-findings.md) for evidence, root causes, implementation state and test mapping.
