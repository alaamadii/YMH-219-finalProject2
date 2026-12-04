# P0–P2 engineering findings register

Audit date: 2026-11-05

Audited baseline: `main` at `ba1808d7702039ffcf587d9f2430dcd9c7608c08` (PR #14 merge)

Implementation branch: `audit/p0-p2-engineering-hardening`

Post-audit note: PR #15 was merged into `main` as `53a6589`. Status lines below are reconciled to that outcome; open and deferred findings remain explicit.

Severity definitions follow the audit brief: Critical indicates release-blocking exposure/data loss; High indicates core integrity, concurrency or reliability failure; Medium indicates important maintainability, performance, validation or test debt; Low indicates limited operational impact. No Critical finding was identified. “Implemented locally” is not equivalent to merged or CI-verified.

## PBL-AUD-001 — Vulnerable transitive dependency graph

- **Component / severity:** Dependencies and CI / High
- **Description:** EF Core 10.0.0 resolved `SQLitePCLRaw.lib.e_sqlite3` 2.1.11 and design-time cryptography packages with known high/moderate advisories. Release builds emitted 15 NuGet audit warnings.
- **Evidence:** Baseline `dotnet list ... --vulnerable --include-transitive`; `dotnet nuget why` traced SQLite to `Microsoft.EntityFrameworkCore.Sqlite` and cryptography packages to `Microsoft.EntityFrameworkCore.Design`.
- **Root cause:** Direct EF packages were pinned to the initial 10.0.0 release and CI did not enforce NuGet audit results.
- **Solution:** Upgrade Sqlite/Design to 10.0.14; fail NU1901–NU1904; run explicit transitive audit in CI.
- **Status:** Implemented and merged in PR #15; CI run 41981761524 passed.
- **Tests / docs:** Full build/test suite; `Directory.Build.props`; CI workflow; audit report security section.

## PBL-AUD-002 — Timestamp-based optimistic concurrency

- **Component / severity:** Project/task persistence / High
- **Description:** `UpdatedAtUtc` was both business timestamp and compare-and-swap token. Equal timestamps were valid in the domain but saves required a strictly later timestamp, and timestamp precision was not a robust write version.
- **Evidence:** PR #12/#14 limitations; original `ProjectAggregateStore` and `TaskAggregateStore`; no same-timestamp conflict test.
- **Root cause:** A provisional timestamp strategy was merged without the planned revision migration.
- **Solution:** Add positive integer `Revision` columns; load `VersionedAggregate<T>`; perform atomic conditional updates and revision increments; add explicit task/project conflict tests.
- **Status:** Implemented through `HardenPersistenceModel` and merged in PR #15; CI passed.
- **Tests / docs:** Same-timestamp stale-writer, missing-record, archived-parent and revision-constraint tests; ADR 0002.

## PBL-AUD-003 — Missing EF model snapshot and unsafe migration evolution

- **Component / severity:** EF migrations / High
- **Description:** The hand-authored initial migration had no model snapshot. EF tooling could not reliably compute the next incremental schema diff.
- **Evidence:** Only `202611030001_InitialSchema.cs` existed; P2.2 documentation explicitly warned that future migration generation was unsafe.
- **Root cause:** Initial migration was authored manually without completing EF migration metadata.
- **Solution:** Pin local `dotnet-ef` 10.0.14, establish the current baseline snapshot without replacing the applied migration, generate and review an incremental hardening migration, and gate `has-pending-model-changes` in CI.
- **Status:** Implemented and merged in PR #15; CI passed. The original nonstandard migration ID remains as a documented compatibility limitation (PBL-AUD-011).
- **Tests / docs:** Fresh/upgrade migration tests, runtime model-parity assertion, CI parity command, P2.2 docs and ADR 0002.

## PBL-AUD-004 — Database constraints did not fully reinforce domain bounds

- **Component / severity:** SQLite schema / High
- **Description:** SQLite ignores EF `HasMaxLength` as an enforcement mechanism. Several descriptions/content fields were unbounded, and non-blocked tasks could retain a block reason when data was written outside the domain path.
- **Evidence:** Initial SQL and EF model; P2.1 documentation acknowledged missing CHECK coverage.
- **Root cause:** The first schema focused on relationship/status constraints and deferred complete bounded-text enforcement.
- **Solution:** Add CHECK constraints for project/milestone/task descriptions, knowledge content, decision fields, evidence label/URL, exact blocked-state consistency, and positive revisions. Invalid legacy rows roll back migration after backup; they are not silently altered.
- **Status:** Implemented and merged in PR #15; CI passed.
- **Tests / docs:** Malformed text/task-state/revision tests; invalid legacy migration rollback/preservation test; P2.1/P2.2 docs.

## PBL-AUD-005 — Initialization race and failed-open recovery gaps

- **Component / severity:** Local database initialization / High
- **Description:** Multiple processes could concurrently inspect/apply migrations. A failed corrupt-file open could remain pooled and temporarily lock the rejected database on Windows.
- **Evidence:** Original initialization had no startup lock; new corruption regression reproduced the pooled file lock.
- **Root cause:** SQLite write serialization was relied upon without serializing the multi-step integrity/backup/migration startup sequence; failed connections were closed but not cleared from the pool.
- **Solution:** Add a bounded cross-process file lock, clear a failed SQLite connection from its pool, and retain fail-closed quick-check/backup/migration behavior.
- **Status:** Implemented and merged in PR #15; CI passed. Disk-full and permission-denied fault injection remain open under PBL-AUD-010.
- **Tests / docs:** Eight concurrent initializers, corrupt-file preservation/unlock, WAL/timeouts, idempotency and upgrade tests.

## PBL-AUD-006 — Quadratic dependency-graph rehydration

- **Component / severity:** Domain dependency graph / Medium
- **Description:** Constructing a persisted graph called incremental path search for each edge, making long chains O(V×(V+E)), effectively O(V²) for a chain.
- **Evidence:** Original constructor loop called `AddDependency` for every persisted edge.
- **Root cause:** The interactive edge-add algorithm was reused for bulk snapshot validation.
- **Solution:** Load validated edges once and apply Kahn whole-graph cycle detection in O(V+E). Keep iterative O(V+E) reachability for individual additions.
- **Status:** Implemented and merged in PR #15; CI passed.
- **Tests / docs:** 10,000-node domain chain and cyclic persisted snapshot tests; 2,000-edge SQLite recursive-CTE test.

## PBL-AUD-007 — CI quality and supply-chain gates were incomplete

- **Component / severity:** P0 CI / Medium
- **Description:** CI only restored, built and tested. It did not enforce analyzers, formatting, migration parity or dependency audit; action tags were mutable and an obsolete feature branch remained in the push trigger.
- **Evidence:** Baseline `.github/workflows/dotnet.yml`.
- **Root cause:** The foundation workflow was not updated as persistence complexity grew.
- **Solution:** Add warnings/analyzers as errors, NuGet audit enforcement, formatter verification, migration parity, explicit dependency audit, least-privilege permissions, concurrency cancellation, pinned official action SHAs, local tool restore and PR template.
- **Status:** Implemented and merged in PR #15; CI run 41981761524 passed.
- **Tests / docs:** Local equivalents run; workflow and README commands updated.

## PBL-AUD-008 — Repository documentation materially lagged implementation

- **Component / severity:** Documentation / Medium
- **Description:** README, architecture, roadmap and delivery plan still claimed no domain/database implementation or listed P1.2/P2 as future work after PR #14.
- **Evidence:** Baseline documentation compared with merged PRs #6–#14 and source tree.
- **Root cause:** Phase-level documents were added per PR but top-level status documents were not reconciled.
- **Solution:** Update current inventory, phase status, limitations, verification commands and persistence decisions; add audit documents.
- **Status:** Implemented and merged in PR #15; CI passed.
- **Tests / docs:** Documentation diff and link review; no runtime test applies.

## PBL-AUD-009 — P2.3 is only a project/task subset

- **Component / severity:** Application/persistence completeness / Medium
- **Description:** Milestone, knowledge, technical decision and evidence rows exist, but there are no application ports, validated rehydration or CRUD stores for them. There is no complete cross-aggregate application service/unit of work.
- **Evidence:** Solution inventory and P2.3 slice documents; only project/task stores exist.
- **Root cause:** PRs #11–#14 intentionally delivered P2.3 in slices and stopped after task updates.
- **Recommended solution:** Finish one focused persistence/application vertical at a time, beginning with milestones, then knowledge/decision/evidence; enforce archived-project and project-ownership rules with real SQLite tests.
- **Status:** Partially resolved after the audit: milestone/knowledge/decision/evidence add/load/list/update stores are implemented and locally verified on `feat/complete-persistence-services`. Complete use-case services and cross-record workflows remain open; PR/CI review is pending.
- **Test coverage:** None for missing workflows; schema-only relationship tests exist.
- **Related docs:** P2.3 architecture and roadmap.

## PBL-AUD-010 — Backup operations are not a complete recovery product

- **Component / severity:** Reliability and local data security / Medium
- **Description:** Pre-migration online backup exists, but retention, explicit ACL review, encryption-at-rest, disk-full/permission failure injection, backup validation beyond open/read tests, and user-facing restore are absent.
- **Evidence:** `LocalDatabase`, P2.2 document and product F10 acceptance criteria.
- **Root cause:** PR #10 deliberately limited scope to backup-before-migration; restore belongs to P10.
- **Recommended solution:** Implement verified backup/restore with retention and recovery UX in a dedicated P10 PR; test disk-full/permission/interruption paths on Windows.
- **Status:** Partially resolved after the audit: validated manual backup and atomic restore core are implemented locally on `feat/complete-persistence-services`. Recovery UI, encryption/ACL review, and Windows permission/disk-full/interruption fault injection remain open; PR/CI review is pending.
- **Test coverage:** Upgrade backup content, malformed-migration recovery, manual backup/restore round trip, safety backup content, corrupt-source preservation, and no-overwrite tests cover the implemented subset.

## PBL-AUD-011 — Legacy initial migration ID is nonstandard

- **Component / severity:** EF tooling compatibility / Medium
- **Description:** `202611030001_InitialSchema` has a 12-digit prefix rather than EF's generated 14-digit timestamp format. Runtime discovery/application works, but targeting it by name/ID through `IMigrator` is unreliable.
- **Evidence:** Audit upgrade harness and `dotnet ef migrations list`; direct target resolution failed while normal initialization succeeded.
- **Root cause:** The migration was manually named.
- **Recommended solution:** Preserve the applied ID/history for compatibility. Do not rename or rewrite it casually. Use the new snapshot for future incremental migrations; if history normalization is ever required, design and test a dedicated compatibility migration on copied databases.
- **Status:** Open, documented, non-blocking for forward migration.
- **Test coverage:** Fresh and legacy forward-upgrade paths pass.

## PBL-AUD-012 — DateTimeOffset query policy remains narrow

- **Component / severity:** Query correctness / Low
- **Description:** SQLite provider storage does not support all DateTimeOffset ordering/arithmetic translations. Current repository ordering avoids DateTimeOffset and equality predicates are exercised, but future chronological queries could regress.
- **Evidence:** PR #13 translation fix, query search, P2.1 documentation.
- **Recommended solution:** Translation-test each new chronological query; introduce UTC ticks/normalized ISO columns only through a reviewed migration if required.
- **Status:** Open guardrail; no current failing query found.
- **Test coverage:** Current task/project list and concurrency queries execute against real SQLite.

## PBL-AUD-013 — Product performance and end-to-end acceptance are not measurable yet

- **Component / severity:** Performance/UI acceptance / Low
- **Description:** There is no desktop shell or dashboard, so the three-second dashboard target, UI-thread responsiveness and cancellation behavior cannot be benchmarked.
- **Evidence:** No WinForms project or composition root exists.
- **Recommended solution:** Establish representative datasets and UI/application benchmarks with P3/P4; do not infer user-perceived performance from backend unit tests.
- **Status:** Open and deferred by design.
- **Test coverage:** Backend bounded pagination and large-graph correctness tests only.
