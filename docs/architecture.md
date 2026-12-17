# Project Brain Lite architecture

## Dependency boundaries

```mermaid
flowchart TB
  UI[Standard WinForms Desktop\nDevExpress option pending] --> APP[Application\nuse cases, ports, read models]
  APP --> DOMAIN[Domain\nentities, invariants, deterministic rules]
  INFRA[Infrastructure\nSQLite, files, credentials, OpenAI] --> APP
  INFRA --> DOMAIN
  TESTS[Tests] --> DOMAIN
  TESTS --> APP
  TESTS --> INFRA
```

Domain has no EF Core, filesystem, UI, or network dependency. Application orchestrates use cases and declares ports. Infrastructure implements those ports. `ProjectBrain.Desktop` is the composition and presentation boundary; event handlers delegate to Application services.

## Runtime data flow

```mermaid
flowchart LR
  USER[Engineer] -->|WinForms UI commands| USE[Application services]
  USE --> RULES[Domain rules]
  USE --> PORTS[Application ports]
  PORTS --> DB[(Per-user SQLite)]
  PORTS --> FILES[Backup / onboarding JSON]
  PORTS --> VAULT[Windows Credential Manager]
  PORTS -->|approved prompt only| OPENAI[OpenAI Responses API]
  DB --> DASH[Offline dashboard / timeline / next actions]
```

Core project management, progress, next actions, prompts, briefs, timeline, export, and recovery do not require OpenAI. AI enhancement is optional and gated by preview approval.

## Implemented backend

- Project, planning, knowledge, decision, evidence, and activity domain models.
- EF Core SQLite schema with eight forward migrations, constraints, indexes, initialization locking, integrity checking, WAL, and pre-migration backups.
- Project-scoped stores, optimistic revisions, cycle-safe dependencies, archived-project write guards, recoverable child archival, and transactional activity events.
- Project, planning, knowledge, dashboard, next-action, prompt, OpenAI, onboarding, backup, and restore application/infrastructure slices.
- Protected OpenAI credentials in Windows Credential Manager.
- Strict single-project onboarding JSON v3 with phase and tag transfer, sanitization, bounds, v1/v2 import compatibility, new-identity import, and no overwrite.
- 185 automated unit, real-SQLite, and WinForms smoke tests in the current Release suite.

## Desktop presentation and remaining release boundary

`DesktopServices.CreateAsync` awaits `LocalDatabase.InitializeAsync` before constructing stores and services. `MainForm` centrally tracks the selected project and guards asynchronous project views against stale results. Views cover project/dashboard, planning, knowledge/decisions, evidence/timeline, prompts, onboarding, and backup/settings. The UI uses the existing application rules for revision checks, task transitions, dependency cycles, archive/restore, sanitization, and recovery. Release tests passed 185/185, including a real form message-loop switch between two SQLite projects. The win-x64 executable opened and closed locally with exit code 0.

Manual dialog traversal, accessibility/high-DPI checks, real screenshots, clean-machine installation, and academic acceptance of a standard WinForms alternative remain open. DevExpress is not referenced by the desktop project; the trial does not authorize application development under the current EULA.

The approved visual references in `docs/ui-design/` are implemented only in `ProjectBrain.Desktop` with native WinForms controls and centralized `UiTheme` tokens. A navigation rail, project selector, dashboard/project cards, task board, knowledge detail view, evidence timeline, and data-safety tools use existing Application services. `docs/agent/UI_DESIGN_PLAN.md` records the mapping and visual acceptance gates. This presentation boundary permits a future licensed control replacement without changing Domain or Application services.

The academic PDF recommends trial use, but official DevExpress WinForms EULA §1.4 prohibits creating applications/projects with that trial. Installed 26.1.7 binaries and a successful independent package restore are compatibility evidence only. The user authorized a standard WinForms implementation without DevExpress; this can satisfy desktop workflow goals but cannot satisfy the PDF's DevExpress interface requirement. Genuine screenshots, high-DPI and screen-reader review, clean-machine installation, and full F01–F11 manual acceptance remain pending. DevExpress support confirmed on 2026-12-11 that no free student licence is offered; suitable licensing is required for the academic DevExpress criterion.
