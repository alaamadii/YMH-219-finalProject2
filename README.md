# Project Brain Lite

**Official Turkish title:** Yapay Zekâ Destekli Yazılım Projesi Bilgi ve Geliştirici Oryantasyon Sistemi

Project Brain Lite is a local-first Windows desktop product under active development for organizing software-project knowledge, progress, technical decisions, onboarding context, and optional user-controlled AI assistance.

## Current implementation

The repository contains the backend foundation merged through PR #19, Phase 1 domain policy merged through PR #21, and restart-safe development-phase persistence merged through PR #22. This local feature branch integrates phase use cases and backend acceptance coverage:

- Dependency-free domain models for projects, milestones, tasks, dependency graphs, knowledge, decisions, evidence references, and deterministic progress.
- A project-owned development-phase model (`Unknown → Requirements → Design → Implementation → Testing`) with one-step rework transitions, kept distinct from project lifecycle.
- An enforced task transition matrix that rejects unapproved status jumps without partial mutation.
- Restart-safe development-phase persistence with its own optimistic revision, forward-only schema/backfill migrations, and transactional activity events.
- Application-layer persistence contracts and immutable read models.
- SQLite and EF Core 10 mappings, constraints, indexes, eight forward migrations, initialization, pre-migration backups, and WAL configuration.
- Project, task, milestone, knowledge, decision, and evidence persistence with bounded no-tracking reads and validated rehydration.
- Revision-based optimistic concurrency for mutable aggregates, archived-project write guards, evidence task ownership, and atomic cycle-safe dependency writes.
- Recoverable child-record archival for milestones, tasks, knowledge, decisions, and evidence, with active-query filtering, relationship guards, preserved tags, and transactional timeline events.
- A UI-independent project workspace service for create, read, bounded search, edit, lifecycle change, archive, restore, and explicit concurrency conflicts.
- UI-independent planning and knowledge services for revision-safe milestone/task workflows, blocker resolution, reopening, normalized knowledge tags, decisions, evidence, and project-scoped search.
- An offline project dashboard read model with truthful bounded states, progress, blockers, deterministic actions, recent activity, and a documented representative benchmark.
- Deterministic, offline, explainable next-action ranking from typed task snapshots and persisted dependencies.
- Immutable project-scoped activity events recorded transactionally with successful mutations and exposed through bounded timeline filters.
- Offline feature/bug/refactor/test prompt templates with explicit context, source labels, bounded input, and conservative secret-risk redaction.
- Optional OpenAI Responses API enhancement with explicit approval, safe typed failures, bounded retries, non-retained requests, and Windows Credential Manager key storage.
- Validated online database backup and atomic restore operations with pre-restore safety backups and bounded automatic retention.
- Recovery fault hardening with automatic post-replacement rollback, deterministic interruption/write-failure coverage, and temporary-artifact cleanup.
- Deterministic project briefs and strict, sanitized, single-project onboarding JSON v3 with development phase and knowledge-tag transfer, transactional new-identity import, and safe v1/v2 import compatibility.
- Maintained architecture/data-flow, migration, onboarding format, threat-model, troubleshooting, release-readiness, and Turkish report documentation.
- xUnit domain and real-SQLite integration tests.

The DevExpress WinForms application, backup/restore UI, activity timeline presentation, OpenAI consent/settings UI, and onboarding UI are not implemented. DevExpress WinForms 26.1.7 and its local NuGet feed are installed on the development machine, and the package targets .NET 10. The available installation is a Universal Trial; the [DevExpress WinForms EULA](https://www.devexpress.com/Support/EULAs/winforms-controls.xml) does not authorize creating this application. On 2026-12-11, DevExpress support confirmed that it does not offer a free student licence; UI work therefore remains blocked unless an authorized full licence or separate written authorization is obtained. No F01–F11 feature is accepted end to end. See the architecture and operations notes under `docs` for verified scope and remaining risks.

## Desktop completion and licensing checkpoint

The university's four-page project handout explicitly recommends the DevExpress 30-day trial, but [DevExpress WinForms EULA §1.4](https://www.devexpress.com/Support/EULAs/winforms-controls.xml) prohibits creating an application or project with a trial license. DevExpress 26.1.7 Trial is installed and package restoration succeeded locally; neither establishes permission to implement or distribute this application. The desktop project, user workflows, executable, screenshots, and live UI acceptance remain pending an eligible license or written authorization. The repository's prior backend result is 180 passing Release tests and eight migrations; see the current [handoff](docs/agent/HANDOFF.md) for evidence and limits.

## Requirements

- .NET SDK 10
- Git
- Visual Studio 2026 recommended for future WinForms development
- DevExpress WinForms authorization that permits project development before P3 UI work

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
