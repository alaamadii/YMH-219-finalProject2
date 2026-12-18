# Project Brain Lite architecture

## Dependency boundaries

```mermaid
flowchart TB
  UI[DevExpress WinForms 26.1.7 Desktop\nIUiControlFactory + UiTheme] --> APP[Application\nuse cases, ports, read models]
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
- Deep repository intelligence (`ProjectFolderScanner` + `GitWorkspaceInspector`) and structured local Ollama project analyst (`OllamaProjectAnalyst` + `docs/ollama/ProjectBrainAnalyst.Modelfile`) with interactive DevExpress Review & Sync (`ProjectIntelligenceDialog`) and offline Deep Scan fallback. See [application-p10-project-intelligence.md](architecture/application-p10-project-intelligence.md).
- 193 automated unit, project intelligence (including code-only module/stub extraction), real-SQLite, and DevExpress WinForms smoke tests in the current Release suite.

## Desktop presentation and remaining release boundary

`DesktopServices.CreateAsync` awaits `LocalDatabase.InitializeAsync` before constructing stores and services. `MainForm` (`XtraForm`) centrally tracks the selected project and guards asynchronous project views against stale results. Views cover workspace, dashboard, projects, planning, knowledge/decisions, evidence/timeline, prompts, onboarding, and backup/settings. The UI uses the existing application rules for revision checks, task transitions, dependency cycles, archive/restore, sanitization, and recovery. Release tests passed 189/189, including DevExpress control assertions, a real form message-loop switch between two SQLite projects, folder-to-Codex workflow, and full 9-page Dark/Light traversal.

All presentation controls are constructed through `IUiControlFactory` (`DevExpressUiControlFactory`) and `UiTheme` using DevExpress WinForms 26.1.7 (`XtraForm`, `XtraTabControl`, `GridControl`/`GridView`, `AccordionControl`, `BarManager`, `SimpleButton`, `TextEdit`, `MemoEdit`, `ComboBoxEdit`, `ProgressBarControl`, `MarqueeProgressBarControl`, `SplitContainerControl`, `PanelControl`, `LabelControl`, `XtraMessageBox`, `XtraOpenFileDialog`, `XtraSaveFileDialog`, `XtraFolderBrowserDialog`) with the `WXI` vector skin (`Darkness` and `Default` palettes) synced to the AxiomNode `ThemePalette`. Domain, Application, and Infrastructure remain free of UI and DevExpress references, keeping room to evolve or swap presentation components independently.

Manual dialog traversal, accessibility/high-DPI checks, clean-machine installation, and final F01–F11 live acceptance remain manual delivery checks.
