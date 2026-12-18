# PR roadmap and delivery tracking

## Desktop checkpoint (2026-12-13)

The local `ProjectBrain.Desktop` standard WinForms application now covers the main workflows through existing application services. The current Release suite passes 185/185 tests, the win-x64 executable was published and opened locally, and a real form smoke test checked project switching. Earlier roadmap rows below describe prior PR states and may call UI work pending; use this checkpoint and `docs/agent/PROGRESS.md` for the current local branch. Manual F01-F11, screenshots, clean-machine checks, and the university's DevExpress criterion remain open.

**2026-12-13 desktop checkpoint:** Standard WinForms screens and a local executable now exist; Release tests passed 185/185 and a real form project-switch smoke test passed. The academic DevExpress criterion remains open because official [WinForms EULA §1.4](https://www.devexpress.com/Support/EULAs/winforms-controls.xml) prohibits application development with the installed trial. The PR rows below are historical tracking; manual F01-F11 and screenshots are pending.

This tracker complements the [MVP master plan](../mvp-delivery-plan.md) and [acceptance matrix](../acceptance-matrix.md). **Do not mark implementation complete until the PR is merged and acceptance evidence is recorded.**

| Work package | Scope | Dependency | Status / evidence |
| --- | --- | --- | --- |
| P0.2 | Solution and tests | none | Merged [PR #1](https://github.com/alaamadii/theProbrain/pull/1) |
| P0.4 | Approved scope and documentation | P0.2 | Merged [PR #2](https://github.com/alaamadii/theProbrain/pull/2), reconciled by [PR #3](https://github.com/alaamadii/theProbrain/pull/3) |
| P1.1 | Project aggregate and tests | P0 | Merged [PR #4](https://github.com/alaamadii/theProbrain/pull/4) |
| P0.1 | Environment/DevExpress verification | P0 | .NET 10 and CLI WinForms build verified; DevExpress WinForms 26.1.7, assemblies, and local feed installed and compatible with `net10.0-windows`. Available Universal Trial does not authorize creating this application under its EULA; DevExpress support confirmed on 2026-12-11 that no free student licence is offered |
| P0.3 | PR template, formatting and CI hardening | P0 | Merged [PR #15](https://github.com/alaamadii/theProbrain/pull/15); verification check passed |
| P1.2 | Milestones/tasks/dependencies | P1.1 | Merged [PR #6](https://github.com/alaamadii/theProbrain/pull/6); audited with added graph regressions |
| P1.3 | Knowledge/decisions/evidence domain | P1.2 | Domain merged in [PR #7](https://github.com/alaamadii/theProbrain/pull/7); persistence and workflows merged in [PR #17](https://github.com/alaamadii/theProbrain/pull/17); recoverable archival merged in [PR #18](https://github.com/alaamadii/theProbrain/pull/18); UI pending |
| P1.4 | Domain rules, progress, UML review | P1.3 | Deterministic count-based progress and the initial domain review merged in [PR #8](https://github.com/alaamadii/theProbrain/pull/8). The development-phase model and enforced task transition matrix merged in [PR #21](https://github.com/alaamadii/theProbrain/pull/21) as `96e81c0` after successful CI |
| P2.1 | Database schema and mappings | P1 | Merged PR #9; hardened in PR #15; development-phase schema merged in [PR #22](https://github.com/alaamadii/theProbrain/pull/22) (`ba30825`) |
| P2.2 | Migrations and initialization | P2.1 | Merged PR #10; snapshot/upgrade/recovery hardening merged in PR #15; separate phase schema/backfill migrations and upgrade tests merged in PR #22 |
| P2.3 | Repository and transaction slices | P2.2 | Project/task work merged through PR #15; content stores merged in PR #17; revision-safe transactional development-phase store merged in PR #22 |
| P3.1 | Project workspace application service | P2 | Backend merged in PR #17 with real-SQLite tests; UI pending |
| P3.2–P3.3 | Desktop shell and overview | P3.1 | Workspace and dashboard backends and 11.01 ms representative benchmark are implemented. Standard WinForms shell is underway; DevExpress variant and academic criterion require eligible licensing. |
| P4.1–P4.2/P4.4 | Task workflows, progress query and UI | P3 | Core orchestration and recoverable milestone/task archival merged in PR #18; UI pending |
| P4.3 | Deterministic What's Next | P2 task persistence | Backend merged in PR #17; UI pending |
| P5.1–P5.4 | Knowledge, decisions, evidence | P3 | Core workflows, normalized tags/search and recoverable archival are implemented; UI pending. Onboarding tag transfer is part of P9/PR #18 |
| P6.1–P6.3 | Timeline and project memory | P4/P5 | Transactional activity model, migration and filtered reads merged in PR #17; UI pending |
| P7.1–P7.2 | Offline templates, bounded context and secret-risk redaction | Selected project/task context | Backend merged in PR #17; UI pending |
| P7.3 | Prompt editor/copy/history UI | P7.1–P7.2/P3 | Standard WinForms UI is underway; retention policy pending. |
| P8.1–P8.3 | Optional OpenAI provider, approval gate and protected credential | P7 | Core merged in PR #17; consent/settings UI and live-account verification pending |
| P9.1–P9.3 | Brief, sanitized onboarding JSON and transactional import | Persisted project content/P4 | v1 core merged in PR #17; schema v2 tag transfer and safe v1 compatibility merged in PR #18; preview/import UI pending |
| P10.1 | Validated database backup/restore core | P2 | Core merged in PR #17; rollback and fault hardening merged in PR #19. Checkpoint, foreign-key and no-overwrite hardening is in this local feature branch; recovery UI remains pending |
| P10.2–P10.4 | Threat model, fault injection and release security | P8/P9/P10.1 | Recovery fault-injection, rollback, cleanup, retention, and migration-failure coverage merged in PR #19; manual Windows ACL and clean-machine tests remain pending |
| P11.1–P11.4 | Full UI acceptance and release | All | Release notes and Turkish report drafts exist; standard WinForms UI, screenshots, packaging and F01–F11 acceptance remain pending actual verification. DevExpress criterion separately blocked. |

## Update rules
- Record actual PR link, commit and test evidence when each package is delivered.
- If scope changes, update the master plan, acceptance criteria and ADRs in the same PR.
- PR statuses should reflect GitHub reality, not inferred progress.
- Avoid implementation claims based solely on documentation.
