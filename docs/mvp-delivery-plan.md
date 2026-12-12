# Project Brain Lite — MVP delivery master plan

**Status:** Active execution baseline; backend implementation is locally verified, while the DevExpress desktop release remains blocked.
**Updated:** 2026-12-12
**Audience:** project owner, contributors, university reviewer
**Canonical requirements:** [Product Scope v1.0](product-scope-v1.md) · [Acceptance Matrix](acceptance-matrix.md) · [Documentation Standards](development/documentation-standards.md)

## 1. Mission and boundaries

Build a professional, secure, local-first Windows desktop workspace for a software engineer managing multiple projects. It must answer **where are we, what is done/verified, what is blocked, what next, and why**, using persisted data rather than an AI call at every launch. The developer may select tasks, preview context, generate/edit/copy prompts locally, and optionally enhance them with OpenAI. The developer can export a sanitized project-specific onboarding package.

**MVP includes:** multi-project CRUD, project lifecycle/phase, milestones and tasks, progress, evidence and verification, knowledge and decisions, activity timeline, deterministic next actions, prompt templates and OpenAI integration, project brief, onboarding export/import, local database, backup/restore, security/settings, DevExpress WinForms UX.

**Not MVP:** team accounts/invitations/authorization, cloud sync, public REST API, autonomous agents, continuous repository scanning, automatic GitHub synchronization. Team-ready concepts may be documented but not built.

## 2. Development rules

- No direct development on `main`. One reviewable PR per coherent deliverable. User manually reviews and merges; no force push.
- Every PR has explicit scope/out-of-scope, updated documentation, tests, security impact, CI evidence, manual acceptance and limitations.
- Domain does not depend on UI or persistence; Application depends on Domain; Infrastructure implements Application contracts; WinForms is the composition/UI boundary.
- No secrets, private project data or generated build artifacts committed. No claimed verification without actual evidence.
- Use `docs/acceptance-matrix.md` to map feature IDs to PRs, tests and manual verification.

## 3. Dependency overview

```mermaid
flowchart LR
  P0[Foundation and CI] --> P1[Domain]
  P1 --> P2[Persistence]
  P2 --> P3[Project workspace]
  P3 --> P4[Planning and next actions]
  P3 --> P5[Knowledge and evidence]
  P4 --> P6[Timeline and project memory]
  P5 --> P6
  P6 --> P7[Prompt templates]
  P7 --> P8[OpenAI]
  P5 --> P9[Onboarding export/import]
  P6 --> P9
  P2 --> P10[Backup and security review]
  P8 --> P11[Integrated desktop MVP]
  P9 --> P11
  P10 --> P11
```

Cross-cutting security, documentation and automated testing apply to **every** phase, not just P10. UI/UX prototypes and WinForms shell should be developed **incrementally after foundation**, not postponed until all backend work is complete; P11 is final integration, not the first UI code.

## 4. Phase-by-phase execution

### P0 — Development environment, repository and quality gates
**Goal:** reproducible .NET 10 solution and contributor workflow.
**Work packages:**
- P0.1 .NET 10 SDK and Windows Desktop build capability (the Visual Studio desktop workload is optional for the verified CLI workflow), Git, and DevExpress version/license check.
- P0.2 Solution structure: Domain, Application, Infrastructure, xUnit tests, dependency references, `.gitignore`, README.
- P0.3 GitHub Actions restore/build/test, PR template, branch policy, code formatting and baseline dependency audit.
- P0.4 Product scope, architecture overview, security baseline, ADR process, acceptance matrix.
**Exit:** reproducible build/test, clean CI, documented environment, PR review workflow. **Evidence:** merged PRs and CI runs.
**Current:** foundation, product documentation, and PR #15 quality hardening are merged. .NET 10 and CLI WinForms build support are verified. DevExpress WinForms 26.1.7 and a local package feed are installed and target-compatible; the installed Universal Trial does not authorize creating this application under its EULA. DevExpress support confirmed on 2026-12-11 that no free student licence is offered, so an authorized full licence or separate written authorization remains the P3 blocker.

### P1 — Domain modeling and OOP rules
**Goal:** stable business language independent of database/UI.
**Work packages:**
- P1.1 SoftwareProject aggregate: identity, lifecycle, validation, archive/restore and tests.
- P1.2 Milestone and ProjectTask entities: priorities, states, timestamps, dependency relationships, blockers and legal transitions. Distinguish `Completed` from `Verified`.
- P1.3 KnowledgeEntry, TechnicalDecision, EvidenceReference and activity event vocabulary.
- P1.4 Define project development phase separately from project lifecycle; deterministic progress rules; ownership invariants; UML diagrams and domain test matrix.
**Exit:** documented entities and invariants, unit tests for transitions, invalid inputs, cycles and cross-project relationships. **Do not** implement EF Core here.
**Current:** P1.1–P1.3 and the initial deterministic-progress/ownership portion of P1.4 merged in PRs #4, #6, #7 and #8. The approved development-phase sequence, one-step rework rules, and exhaustive task-status transition matrix were merged in PR #21 after successful CI. Phase 1 is complete. Development-phase persistence is implemented on the current P2 branch; application/UI exposure remains later work.

### P2 — SQLite and EF Core persistence
**Goal:** durable project-scoped records.
**Work packages:**
- P2.1 EF Core package/version selection, DbContext, entity configurations, relationships, constraints and indexes; ERD and schema reference.
- P2.2 First migrations, local app-data location, startup migration policy, concurrency/transaction rules.
- P2.3 Application repository contracts and Infrastructure implementations, integration tests using SQLite (not EF InMemory as sole substitute), failure handling.
**Exit:** create/read/update across restart, foreign keys enforced, migrations tested, project isolation verified. **Do not** add cloud server.
**Current:** P2.1/P2.2 and project/task P2.3 slices are merged through PR #15. Remaining content stores, use-case services, and activity transactions merged in PR #17. Recoverable child archival and onboarding-v2 tag transfer merged in PR #18; recovery fault hardening merged in PR #19. The current branch adds the one-to-one development-phase store, schema/backfill migrations, transactional events, and real-SQLite restart/upgrade coverage pending review and merge. User-facing workflows remain pending.

### P3 — Project workspace and first usable desktop shell
**Goal:** user can manage multiple projects in a professional UI.
**Work packages:**
- P3.1 Project application services, DTOs, validation and search/archive operations.
- P3.2 DevExpress WinForms shell, navigation, project switcher, empty/error/loading states and keyboard navigation.
- P3.3 Project overview queries: lifecycle, development phase, last update and truthful missing-data states.
**Exit:** two projects created, switched, archived/recovered and retained after restart. No AI required. Capture real screenshots for user guide.
**Current:** P3.1 project workflows and the P3.3 offline dashboard read model are implemented and locally verified without UI. The representative warm backend query measured 11.01 ms. DevExpress WinForms 26.1.7 is installed and compatible with the .NET 10 target, but the available trial does not authorize development of this application. The shell and dashboard presentation require an authorized full licence or separate written authorization. The development-phase model and P2 persistence store exist, but application exposure remains P3 work; the current dashboard must not infer a phase.

### P4 — Planning, progress and What's Next
**Goal:** reliable work state and explainable next steps.
**Work packages:**
- P4.1 Task/milestone CRUD, priority, status, dependencies, blockers, validation.
- P4.2 Progress computation with documented denominator, completed vs verified and stale/unknown indicators.
- P4.3 Deterministic ranking of actionable next tasks, with explicit explanation; exclude blocked tasks except blocker-resolution actions.
- P4.4 DevExpress task/milestone/next-action views and integration tests.
**Exit:** user can see what is done, verified, blocked and next; same results offline.
**Current:** Milestone/task orchestration, progress/dashboard composition, blocker resolution, reopening, dependencies, deterministic P4.3 ranking, and recoverable non-destructive child archival are implemented and locally verified. UI remains pending.

### P5 — Project knowledge, decisions and evidence
**Goal:** preserve why work happened and what supports it.
**Work packages:**
- P5.1 KnowledgeEntry CRUD/search/tags, architecture/setup notes and project ownership.
- P5.2 TechnicalDecision log: context, alternatives, rationale, consequences and status.
- P5.3 EvidenceReference: links to commits/PRs/tests/docs, source type, user-entered vs independently checked distinction; no false verification.
- P5.4 UI details, validation and project isolation tests.
**Exit:** notes and decisions searchable, evidence visibly labeled, no cross-project leakage.
**Current:** Knowledge and decision workflows, normalized project-scoped tags/search, immutable user-entered evidence references, recoverable child archival, and onboarding v2 tag transfer with v1 compatibility are implemented and locally verified. Evidence trust presentation and UI remain pending.

### P6 — Timeline and persistent project memory
**Goal:** restart and immediately recover important project history.
**Work packages:**
- P6.1 Persist meaningful activity events transactionally with state changes; timestamps and actor/source metadata appropriate to single-user MVP.
- P6.2 Chronological timeline, filtering and links to affected records.
- P6.3 Project brief data aggregator, stale-information warnings and summary snapshots only when justified.
**Exit:** timeline survives restart and only reflects actual persisted changes; summaries cite underlying records.
**Current:** Immutable activity events, forward migration, transactional mutation recording, filtered project reads, restart persistence, and no-history-backfill behavior are implemented and locally verified. Timeline UI remains pending.

### P7 — Offline prompt generation
**Goal:** useful prompts without external API.
**Work packages:**
- P7.1 Prompt template types: feature, bug fix, refactor and tests.
- P7.2 Context selection by project/tasks; bounded context assembly; source labels; secret-risk screening and preview.
- P7.3 Editable/copyable prompt, no AI requirement, optional local history with privacy-safe retention policy.
**Exit:** selected tasks yield reproducible structured prompts offline; user can inspect exactly what is included.
**Current:** Deterministic local templates, bounded explicit context, source labels, and conservative secret-risk redaction are implemented and locally verified. Repository context assembly and editor/copy UI remain pending.

### P8 — OpenAI enhancement
**Goal:** opt-in network AI functionality.
**Work packages:**
- P8.1 Provider abstraction and settings; protected Windows secret storage, never plaintext SQLite.
- P8.2 OpenAI integration with bounded HTTPS requests, cancellation, timeout, rate-limit/backoff, safe error states and cost/token guardrails.
- P8.3 Explicit context preview/approval and clear labeling of AI-generated content; mocked tests for failures and disclosure.
**Exit:** online enhancement works with approved context; offline failure does not erase drafts; no automatic execution of generated content.
**Current:** The Responses API adapter, explicit approval/secret gate, bounded retries/timeouts, safe typed failures, `store: false`, provider-mock tests, and Windows Credential Manager storage are implemented. Consent/settings UI and live-account acceptance remain pending.

### P9 — Project brief and onboarding export/import
**Goal:** hand off one project without exposing other projects or personal settings.
**Work packages:**
- P9.1 Project-specific brief: purpose, stack, phase, decisions, blockers, verified progress, next actions and setup instructions.
- P9.2 Export preview, selectable sections, redaction checks, safe versioned format, size limits, no credentials or unrelated project data.
- P9.3 Strict import validation, safe new project identity mapping, conflict handling and round-trip tests.
**Exit:** export/import succeeds in a separate workspace and security tests find no unrelated project records or stored API keys.
**Current:** Deterministic briefs, sanitized versioned JSON, strict bounded codec, and transactional import with new identity mapping are implemented and locally round-trip tested in a separate workspace. Section-selection/preview/import UI and manual acceptance remain pending.

### P10 — Reliability, security and operations
**Goal:** recoverable, measurable local MVP.
**Work packages:**
- P10.1 Database backup/restore with consistency checks and user-facing recovery workflow.
- P10.2 Threat-model review: files, imports, AI disclosure, secret storage, local permissions and logging.
- P10.3 Dependency audit, malformed inputs, exception paths, performance and UI responsiveness benchmarks.
- P10.4 Security documentation, known limitations and release readiness checklist.
**Exit:** verified restore, no silent data loss in tested scenarios, security controls documented with evidence.
**Current:** P10.1 core online backup and atomic restore operations are implemented and locally verified, including corrupt-input preservation, pre-restore safety backup, post-replacement rollback, deterministic write/interruption faults, artifact cleanup, serialization, and bounded retention. Threat model, limitations, migration, troubleshooting and release-readiness documents exist. User-facing recovery UI, clean-machine validation, and manual Windows ACL testing remain pending.

### P11 — End-to-end MVP acceptance and university handoff
**Goal:** demonstrate complete user journeys in the real desktop app.
**Work packages:**
- P11.1 Integrate and polish DevExpress UI: consistent navigation, accessible states, project dashboard, task views, AI workspace, onboarding.
- P11.2 End-to-end tests and manual acceptance for every F01–F11 in `docs/acceptance-matrix.md`.
- P11.3 Packaging/installer decision, Windows deployment test, user guide, troubleshooting, release notes.
- P11.4 Turkish university report with genuine OOP examples, UML, ERD, real screenshots, test results and constraints.
**Exit:** demonstrate create project → document → track/verify → next action → prompt → safe onboarding export → restart/recover.

## 5. Minimum viable checkpoints

| Checkpoint | User-visible outcome | Prerequisites |
| --- | --- | --- |
| M0 Foundation | Builds, tests, documented architecture | P0 |
| M1 Domain | Testable project/task/knowledge rules | P1 |
| M2 Persistent workspace | Create/switch projects and retain state | P2 + P3 |
| M3 Project intelligence | Track work, evidence and next actions | P4 + P5 + P6 |
| M4 AI and handoff | Prompt generation, OpenAI, onboarding export | P7 + P8 + P9 |
| M5 Release candidate | Backup, security, integrated UI, acceptance | P10 + P11 |

These are **milestones**, not calendar promises. Do not assign dates until task sizing and DevExpress readiness are confirmed.

## 6. PR planning and sequencing

Each work package is a candidate PR, not a fixed PR count. Prefer small PRs that are independently testable. For dependent changes, branch from a merged `main` where possible; if stacking is necessary, declare the dependency and retarget after the base merges. Avoid merging a stacked PR only into a feature branch when the intended target is `main`.

Suggested immediate sequence:
1. Review and merge the P2 development-phase persistence branch after all gates and CI pass.
2. Expose persisted development phase through the P3 application/dashboard contracts without introducing a presentation framework.
3. Resolve DevExpress authorization; do not use the installed trial to create or build the application.
4. After authorization, implement the P3 WinForms shell and continue the user-facing P4–P10 workflows before P11 end-to-end acceptance.

## 7. Nonfunctional and security gates

- **Privacy:** core offline; no cloud upload/telemetry by default; explicit preview before OpenAI transmission.
- **Security:** project-scoped queries/exports, input bounds, Windows-protected credentials, untrusted imports, no arbitrary execution.
- **Data integrity:** migrations, FK constraints, transactions, backup/restore, crash/failure recovery.
- **Performance:** target dashboard load under 3 seconds on a representative local dataset, measure before claiming compliance.
- **UX:** professional DevExpress WinForms, progressive disclosure, keyboard navigation, responsive long-running actions.
- **Documentation:** diagrams and docs evolve with code; do not assert unbuilt features exist.

## 8. Release acceptance scenarios

1. Create two separate projects, edit and archive/recover, restart and confirm persistence and isolation.
2. Record milestones/tasks, complete work, add evidence, explicitly verify, and see truthful progress and next actions.
3. Record architecture/decisions/knowledge; reopen and inspect accurate timeline and project brief.
4. Generate and edit offline prompts from selected tasks; optionally enhance via OpenAI after approving context; recover from network failures.
5. Export one sanitized onboarding package and import it into another workspace; verify no personal settings, API keys or unrelated project content.
6. Backup, change data, restore and verify integrity; execute the whole journey through the actual DevExpress desktop UI.

## 9. Risks and decisions to revisit

| Risk | Mitigation / decision point |
| --- | --- |
| DevExpress trial installed; no free student licence offered | Obtain an authorized full licence or separate written authorization before P3 UI work; do not use the trial to create or build the application or silently substitute controls |
| MVP scope too broad for semester | Deliver vertical slices at M2/M3/M4; defer optional polish without falsely declaring full MVP |
| Domain design incompatible with EF Core | Review mapping strategy during P2 without leaking EF into Domain |
| AI privacy and costs | Opt-in context, size limits, local templates, safe failure |
| Imported content and onboarding leakage | Schema validation, bounded size, strict project filtering, human preview |
| Stacked PR merge confusion | Base each new PR on current main and verify docs after merge |

## 10. Definition of done for each phase

- Code builds, tests pass, and CI results are recorded.
- Acceptance cases for delivered behavior are demonstrated and linked.
- Documentation, diagrams, and security considerations are updated in the same PR.
- Unimplemented or unverified work remains labeled pending.
- The project owner reviews and merges.

## 11. Current factual status

- PRs #1–#5: foundation, approved scope, project aggregate, and delivery planning — merged.
- PRs #6–#8: P1.2–P1.4 domain models and deterministic progress — merged.
- PRs #9–#10: P2.1 schema and P2.2 versioned initialization — merged.
- PRs #11–#14: project/task P2.3 repository, rehydration, concurrency, and dependency slices — merged.
- PR #15 (`audit/p0-p2-engineering-hardening`): dependency, migration, concurrency, initialization, graph-performance, CI, test, and documentation hardening — merged after a successful verification check.
- PR #17 (`feat/complete-persistence-services`): remaining backend services, persistence, timeline, prompts, onboarding v1, and recovery core — merged after successful CI.
- PR #18 (`feat/soft-archive-onboarding-v2`): recoverable child archival and onboarding schema v2/tag compatibility — merged.
- PR #19 (`test/recovery-fault-hardening`): recovery interruption/write-failure and rollback hardening — merged as `bba3485e76418be55c25a01c4f1c768ed2ecad5b`.
- PR #20 (`docs/reconcile-current-status`): project status and DevExpress licensing evidence reconciliation — merged.
- PR #21 (`feat/phase1-domain-completion`): development-phase domain model and legal task transitions — merged as `96e81c0059236d7e400ea156dc9ab91afb9c4218` after successful CI.
- Project workspace, planning, knowledge, dashboard, prompt, OpenAI adapter, onboarding, and recovery application/backend services are present. The current P2 branch adds persisted development phase; its application/dashboard exposure remains pending. No DevExpress UI or F01–F11 end-to-end journey is accepted, and no live OpenAI account call is claimed.
