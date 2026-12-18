# Architecture state

- **Domain:** projects and development phase; milestones, tasks and dependency graph; knowledge, decisions, evidence and activity events. Domain rules do not depend on EF Core or UI.
- **Application:** project, planning, knowledge, dashboard, prompt, onboarding, and recovery use cases with store/adapter interfaces and immutable read contracts. Development-phase changes have a revision-checked service; dashboard, brief and onboarding v3 expose phase.
- **Infrastructure:** EF Core 10 SQLite context, eight forward migration files, repositories and transactional stores, recovery, JSON codec/import, Windows Credential Manager adapter and optional OpenAI HTTP adapter.
- **Tests:** xUnit domain and isolated real-SQLite integration coverage, including a complete two-project backend lifecycle journey and real DevExpress WinForms message-loop tests across all nine views and Dark/Light themes. Current Release suite: 189/189.
- **Presentation boundary:** `ProjectBrain.Desktop` targets `net10.0-windows`, references `DevExpress.Win`, `DevExpress.Win.BonusSkins`, and `DevExpress.Win.Dialogs` (`26.1.7`), initializes the per-user SQLite store, and constructor-injects application services into `MainForm` (`XtraForm`). All UI primitives flow through `IUiControlFactory` (`DevExpressUiControlFactory`) and `UiTheme` (`WXI` vector skin + AxiomNode `ThemePalette`), preserving full modularity and zero UI/DevExpress dependency in Domain, Application, and Infrastructure.

The source of truth for detailed schemas and ports is [architecture.md](../architecture.md) and the architecture documents under `docs/architecture/`.
