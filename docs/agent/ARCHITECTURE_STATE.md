# Architecture state

- **Domain:** projects and development phase; milestones, tasks and dependency graph; knowledge, decisions, evidence and activity events. Domain rules do not depend on EF Core or UI.
- **Application:** project, planning, knowledge, dashboard, prompt, onboarding, and recovery use cases with store/adapter interfaces and immutable read contracts. Development-phase changes have a revision-checked service; dashboard, brief and onboarding v3 expose phase.
- **Infrastructure:** EF Core 10 SQLite context, eight forward migration files, repositories and transactional stores, recovery, JSON codec/import, Windows Credential Manager adapter and optional OpenAI HTTP adapter.
- **Tests:** xUnit domain and isolated real-SQLite integration coverage, including a complete two-project backend lifecycle journey. Final Release suite: 180/180.
- **Presentation boundary:** no executable WinForms shell or DevExpress UI in the solution. Application services expose backend contracts; UI workflows and F01-F11 acceptance remain pending. DevExpress WinForms 26.1.7 Trial is installed but EULA §1.4 prohibits creating applications/projects with it; the university handout's trial recommendation does not establish vendor permission.

The source of truth for detailed schemas and ports is [architecture.md](../architecture.md) and the architecture documents under `docs/architecture/`.
