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

The university PDF requires a working C# WinForms application using DevExpress, a non-Access database, AI support, GitHub history, a written report with real screenshots, and a live demo. DevExpress WinForms 26.1.7 Trial is installed, but official WinForms EULA §1.4 prohibits creating an application or project using the trial. The user therefore authorized a standard WinForms implementation with no DevExpress dependency. This can deliver working desktop workflows, while the academic DevExpress criterion remains unmet. Preserve the backend commits and `6af5434` documentation checkpoint. Do not push, merge, deploy, expose license material, or make a real OpenAI call.

| Milestone | Acceptance target | Status |
| --- | --- | --- |
| M7 | `net10.0-windows` standard WinForms project, solution integration, real services, safe startup | Implemented; startup smoke passed |
| M8 | Navigable shell with central project selection and usable states | Implemented; project switching smoke passed |
| M9 | Dashboard, project CRUD, archive/restore, phase and project isolation | Implemented; service tests and UI switch smoke passed |
| M10 | Milestone and task workflows, dependencies, status, filters and validation | Implemented; backend and UI smoke coverage |
| M11 | Knowledge, decisions, evidence, verification and timeline | Implemented; backend coverage; manual UI check pending |
| M12 | Offline prompts, preview/copy and consented optional AI | Implemented; backend coverage; no real API call |
| M13 | Brief, import/export, backup/restore and settings | Implemented; backend/desktop integration coverage; manual dialogs pending |
| M14 | Consistent UI, keyboard/DPI/accessibility and no broken actions | DPI-aware layout and labels implemented; manual visual/accessibility check pending |
| M15 | UI/integration tests, desktop smoke and independent review | 185/185 Release tests; independent findings fixed; full manual journey pending |
| M16 | Release build, local publish profile and executable verification | Published win-x64 executable opened and closed locally; clean-machine check pending |
| M17 | Reconcile academic and delivery documentation against code and evidence | Updated against verified scope; screenshots/student details pending |

Use only standard WinForms controls in this implementation. DevExpress integration remains a separate blocked academic requirement until a suitable entitlement is available. The executable is `src/ProjectBrain.Desktop/bin/Release/net10.0-windows/win-x64/publish/ProjectBrain.Desktop.exe`; the .NET 10 Windows Desktop Runtime is required. The message-loop smoke test and a direct executable startup passed locally. Manually check every dialog, DPI/keyboard behavior, screenshots, and clean-machine installation before academic delivery.
