# Architecture state

- **Domain:** projects and development phase; milestones, tasks and dependency graph; knowledge, decisions, evidence and activity events. Domain rules do not depend on EF Core or UI.
- **Application:** project, planning, knowledge, dashboard, prompt, onboarding, and recovery use cases with store/adapter interfaces and immutable read contracts. Development-phase changes have a revision-checked service; dashboard, brief and onboarding v3 expose phase.
- **Infrastructure:** EF Core 10 SQLite context, eight forward migration files, repositories and transactional stores, recovery, JSON codec/import, Windows Credential Manager adapter and optional OpenAI HTTP adapter.
- **Tests:** xUnit domain and isolated real-SQLite integration coverage, including a complete two-project backend lifecycle journey and a real WinForms message-loop project switch. Current Release suite: 185/185.
- **Presentation boundary:** `ProjectBrain.Desktop` targets `net10.0-windows`, initializes the per-user SQLite store, and constructor-injects application services into `MainForm`. Standard WinForms screens contain no DevExpress reference. The executable was published and launched locally. DevExpress WinForms 26.1.7 Trial is installed but EULA §1.4 prohibits creating applications/projects with it; the university's DevExpress criterion remains unmet.

The source of truth for detailed schemas and ports is [architecture.md](../architecture.md) and the architecture documents under `docs/architecture/`.
