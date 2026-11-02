# Project Brain Lite

**Turkish title:** Yapay Zekâ Destekli Yazılım Projesi Bilgi ve Geliştirici Oryantasyon Sistemi

A local-first C# desktop application (planned Windows Forms with DevExpress) to organize software-project knowledge, track progress, record technical decisions, prepare developer onboarding, and generate context-aware AI prompts.

## Scope of this branch

Backend **foundation only**: .NET 10 solution, layered projects, starter unit tests, and architecture documentation. No user interface, database, business entities, or AI integrations have been built yet.

## Requirements

- .NET SDK 10
- Git
- Visual Studio 2026 recommended
- DevExpress WinForms integration required later for the university UI

## Build and test

```powershell
dotnet restore ProjectBrainLite.slnx
dotnet build ProjectBrainLite.slnx --no-restore
dotnet test ProjectBrainLite.slnx --no-build
```

## Structure

- `src/ProjectBrain.Domain`: dependency-free domain contracts and rules (future).
- `src/ProjectBrain.Application`: use cases, abstractions and orchestration (future).
- `src/ProjectBrain.Infrastructure`: persistence and AI implementations (future).
- `tests/ProjectBrain.Tests`: xUnit tests.

See [architecture](docs/architecture.md).

## Development workflow

Use a dedicated feature branch and pull request for each increment. Do not commit secrets, database files, or generated build artifacts. No API keys are required for this phase.
