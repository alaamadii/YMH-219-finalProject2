# Desktop completion execution plan

Starting point: merged PR #22, `ba30825`, fetched from `origin/main` on 2026-12-13. Work is on `feat/backend-completion-20261213`. The academic reference is `D:/universty/NTP lab/the final project.pdf`.

| Milestone | Work | Acceptance evidence | Status |
| --- | --- | --- | --- |
| M0 | Reconcile Git, requirements, architecture, and documentation | Clean starting tree; merged PR; baseline PR check 172 tests and eight migrations; current plan | Complete |
| M1 | Phase application service; dashboard, brief, and onboarding integration | Valid transitions, errors, isolation, restart persistence, focused tests | Complete |
| M2 | Two-project SQLite lifecycle acceptance journey | Workflow, import/export, backup/restore, restart and isolation assertions | Complete |
| M3 | Security and runtime readiness | Focused audit, integrity/migration/format/build checks, manual limits | Complete, manual checks recorded |
| M4 | Turkish university report and README | Claims tied to code and verified checks; academic sections | Complete draft; student details/screenshots pending |
| M5 | Presentation and demo script | Clear backend versus planned UI distinction | Complete |
| M6 | Independent review and final verification | Full suite, build, format, migration and security review | Complete |

## Current desktop cycle

The university PDF explicitly requires a working C# WinForms application using DevExpress, a non-Access database, AI support, GitHub history, a written report with real screenshots, and a live demo. DevExpress WinForms 26.1.7 Trial and a local NuGet source are installed. Official DevExpress WinForms EULA §1.4 prohibits creating an application or project using the trial. The handout's advice to use the trial conflicts with this license term. Preserve commits `0fb2376`, `d06be83`, `fa7d235`, and `902f8b4`. Do not push, merge, deploy, expose license material, or make a real OpenAI call.

| Milestone | Acceptance target | Status |
| --- | --- | --- |
| M7 | `net10.0-windows` DevExpress project, solution integration, real services, safe startup, runtime control check | Blocked by trial license |
| M8 | Navigable shell with central project selection and usable states | Blocked by M7 |
| M9 | Dashboard, project CRUD, archive/restore, phase and project isolation | Blocked by M7 |
| M10 | Milestone and task workflows, dependencies, status, filters and validation | Blocked by M7 |
| M11 | Knowledge, decisions, evidence, verification and timeline | Blocked by M7 |
| M12 | Offline prompts, preview/copy and consented optional AI | Blocked by M7 |
| M13 | Brief, import/export, backup/restore and settings | Blocked by M7 |
| M14 | Consistent UI, keyboard/DPI/accessibility and no broken actions | Blocked by M7 |
| M15 | UI/integration tests, desktop smoke and independent review | Blocked by M7 |
| M16 | Release build, local publish profile and executable verification | Blocked by M7 |
| M17 | Reconcile academic and delivery documentation against code and evidence | In progress; no desktop claim |

Resume M7-M16 only when a license that permits application development is available. Run targeted tests during implementation and the full Release suite at an integration boundary. Record build/test logs and exit codes. Do not claim live desktop acceptance without an actual run.
