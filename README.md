# Project Brain Lite

**Official Turkish title:** Yapay Zekâ Destekli Yazılım Projesi Bilgi ve Geliştirici Oryantasyon Sistemi

Project Brain Lite is a local-first Windows desktop product under active development for organizing software-project knowledge, progress, technical decisions, onboarding context, and optional user-controlled AI assistance.

## Current implementation

The repository currently contains the backend foundation through the reviewed P2 persistence slices:

- Dependency-free domain models for projects, milestones, tasks, dependency graphs, knowledge, decisions, evidence references, and deterministic progress.
- Application-layer repository/read-model contracts.
- SQLite and EF Core 10 mappings, constraints, indexes, versioned migrations, initialization, pre-migration backups, and WAL configuration.
- Project and task persistence with bounded no-tracking reads, validated rehydration, revision-based optimistic concurrency, and atomic cycle-safe dependency writes.
- xUnit domain and real-SQLite integration tests.

The DevExpress WinForms application, complete application services, milestone/knowledge/decision/evidence repositories, backup restore workflow, activity timeline, prompt generation, OpenAI integration, and import/export are not implemented. See the [engineering audit](docs/audits/p0-p2-engineering-audit.md) for the verified phase inventory and remaining risks.

## Requirements

- .NET SDK 10
- Git
- Visual Studio 2026 recommended for future WinForms development
- DevExpress WinForms installation and license verification before P3 UI work

## Build, test, and audit

```powershell
dotnet tool restore
dotnet restore ProjectBrainLite.slnx
dotnet build ProjectBrainLite.slnx --configuration Release --no-restore
dotnet test ProjectBrainLite.slnx --configuration Release --no-build
dotnet format ProjectBrainLite.slnx --verify-no-changes --no-restore
dotnet ef migrations has-pending-model-changes --project src/ProjectBrain.Infrastructure/ProjectBrain.Infrastructure.csproj --startup-project src/ProjectBrain.Infrastructure/ProjectBrain.Infrastructure.csproj --context ProjectBrainDbContext --configuration Release --no-build
dotnet list ProjectBrainLite.slnx package --vulnerable --include-transitive --no-restore
```

## Structure

- `src/ProjectBrain.Domain`: business models and invariants; no infrastructure dependencies.
- `src/ProjectBrain.Application`: use-case-facing contracts and immutable application models.
- `src/ProjectBrain.Infrastructure`: EF Core/SQLite persistence and local database initialization.
- `tests/ProjectBrain.Tests`: domain tests and isolated real-SQLite integration tests.
- `docs`: product scope, architecture, security, delivery tracking, and audit evidence.

## Development workflow

Use a dedicated branch and draft pull request for each coherent change. Never push implementation directly to `main`, rewrite shared history, commit secrets/local databases, or claim verification without actual command and CI evidence.
