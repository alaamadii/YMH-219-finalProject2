# Project Brain Lite

**Official Turkish title:** Yapay Zekâ Destekli Yazılım Projesi Bilgi ve Geliştirici Oryantasyon Sistemi

Project Brain Lite is a local-first Windows desktop product under active development for organizing software-project knowledge, progress, technical decisions, onboarding context, and optional user-controlled AI assistance.

## Use a project folder

1. Start the desktop app and choose **Open project folder**. For an existing manually created project, select it and choose **Link this project**.
2. Open **Resume** to see the tracked phase, documented phase, recent notes and activity. **Requirements** and **Next steps** cite the source document and line. **Files** previews Markdown and common source files. Use **Rescan** after editing the repository.
3. Select a recommended task and choose **Draft Codex prompt**. Use **Generate Codex draft** to regenerate after editing the goal or prompt type. The editable prompt uses short excerpts, matching paths and recent session notes. **Copy prompt** copies the reviewed text.
4. Use **Add note** or **Save conversation** before switching projects. The app reopens the last project. The **Notes & conversations** library supports search, editing, and archiving.
5. **Smart Project Analysis (Git + Code + Local Ollama)** walks through the linked repository—inspecting Git branch, recent commits, uncommitted working-tree changes, Markdown checkboxes/status tables/decisions, and source code `TODO`/`FIXME` comments—and combines them with structured JSON reasoning from your local Ollama model. Review the detected **Development Phase**, **Executive Summary**, and categorized **Next / Current / Done / Blocked / Decisions** tables in the DevExpress sync dialog, then apply selected items directly to your SQLite board in one click. Install Ollama, start it, and optionally create the dedicated local profile once:
   ```powershell
   ollama pull qwen2.5-coder:1.5b
   ollama create project-brain-analyst -f docs/ollama/ProjectBrainAnalyst.Modelfile
   ```
   You can switch between any installed local Ollama model (including larger models like `qwen2.5-coder:3b` or `7b`) in **Backup & Settings** or inside the **Smart Project Intelligence** dialog. If Ollama is offline, the app falls back cleanly to **Offline Deep Scan** intelligence.

Folder scanning lists up to 12,000 entries and reads up to 64 Markdown files, prioritizing handoffs, progress and task lists. The scanner reads up to 32K characters per document, skips hidden entries, linked children and common dependency/build directories, and shows partial-scan notices. Folder links and the startup project are local preferences beside the database. Notes, conversations, tasks and saved AI handoffs are in the SQLite backup. Reconnect the project folder after moving to another computer.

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
- Deep repository intelligence (`ProjectFolderScanner` + `GitWorkspaceInspector`) extracting Git branch/commits/uncommitted changes, completed/active/blocked/next items, Markdown status tables, source code `TODO`/`FIXME` annotations, tech stack, and inferred development phase.
- Structured local Ollama project analyst (`OllamaProjectAnalyst`) with strict JSON synthesis, secret redaction, SQLite duplicate detection, custom `docs/ollama/ProjectBrainAnalyst.Modelfile` profile, local model selection, offline Deep Scan fallback, and DevExpress interactive Review & Sync dialog (`ProjectIntelligenceDialog`).
- xUnit domain, project intelligence, and real-SQLite integration tests.

The repository includes a DevExpress WinForms 26.1.7 desktop application in `src/ProjectBrain.Desktop`. Its nine screens use `XtraForm`, `XtraTabControl`, `AccordionControl`, `BarManager` status bar, `GridControl`/`GridView`, `SimpleButton`, `TextEdit`, `MemoEdit`, `ComboBoxEdit`, `ProgressBarControl`, `SplitContainerControl`, `PanelControl`, `LabelControl`, `XtraMessageBox`, and DevExpress file/folder dialogs behind the extensible `IUiControlFactory` and `UiTheme` design system (`WXI` vector skin with Dark/Light mode switching). The dashboard, project cards, task board, knowledge detail view, evidence timeline, prompt editor, onboarding, and backup/settings screens call the existing application services and SQLite stores. Project editing, lifecycle/phase, milestones, dependencies, archive/restore, and explicit task verification remain available. Release tests exercise DevExpress control rendering, project switching, all nine views, theme toggling, and the folder-to-Codex workflow through a real WinForms message loop.

## Desktop completion checkpoint

`ProjectBrain.Desktop` references `DevExpress.Win`, `DevExpress.Win.BonusSkins`, and `DevExpress.Win.Dialogs` (`26.1.7`) from the configured local DevExpress NuGet feed while keeping `Domain`, `Application`, and `Infrastructure` completely free of UI dependencies. The `IUiControlFactory` boundary and centralized `UiTheme` / `ThemePalette` keep room to modify styling, skins, or controls without changing application services or workflows. Full keyboard/high-DPI checks and clean-machine installation remain manual delivery checks.

## Requirements

- .NET SDK 10
- Git
- Visual Studio 2026 recommended for WinForms development
- DevExpress WinForms 26.1.7 packages available via the local DevExpress NuGet feed or configured DevExpress NuGet source

## Build, test, and audit

```powershell
dotnet tool restore
dotnet restore ProjectBrainLite.slnx
dotnet build ProjectBrainLite.slnx --configuration Release --no-restore
dotnet test ProjectBrainLite.slnx --configuration Release --no-build
dotnet format ProjectBrainLite.slnx --verify-no-changes --no-restore
dotnet ef migrations has-pending-model-changes --project src/ProjectBrain.Infrastructure/ProjectBrain.Infrastructure.csproj --startup-project src/ProjectBrain.Infrastructure/ProjectBrain.Infrastructure.csproj --context ProjectBrainDbContext --configuration Release --no-build
dotnet list ProjectBrainLite.slnx package --vulnerable --include-transitive --no-restore
dotnet publish src/ProjectBrain.Desktop/ProjectBrain.Desktop.csproj -c Release -r win-x64 /p:PublishProfile=LocalWin64
powershell -ExecutionPolicy Bypass -File installer/build-setup.ps1
```

Run `src/ProjectBrain.Desktop/bin/Release/net10.0-windows/win-x64/publish/ProjectBrain.Desktop.exe` on Windows with the .NET 10 Windows Desktop Runtime installed. The application creates its SQLite database under `%LOCALAPPDATA%/ProjectBrainLite/projectbrain.db` on first launch. Keep the complete publish directory together. OpenAI enhancement is optional and needs a user-provided key stored in Windows Credential Manager; local prompts work offline. The published executable was opened and closed locally with exit code 0; a clean-machine installation has not been verified.

## Structure

- `src/ProjectBrain.Domain`: business models and invariants; no infrastructure dependencies.
- `src/ProjectBrain.Application`: use-case-facing contracts and immutable application models.
- `src/ProjectBrain.Infrastructure`: EF Core/SQLite persistence and local database initialization.
- `src/ProjectBrain.Desktop`: DevExpress WinForms 26.1.7 presentation, `IUiControlFactory` / `UiTheme` design system, DevExpress XtraPrinting PDF report exporter (`Export PDF report`), and composition root.
- `src/ProjectBrain.Setup` & `installer/build-setup.ps1`: single-file Windows Setup Wizard (`ProjectBrainLite-Setup.exe`) packaging the `win-x64` Release build with Desktop/Start Menu shortcuts and Uninstall registration.
- `tests/ProjectBrain.Tests`: domain tests and isolated real-SQLite integration tests (187 tests).
- `tests/ProjectBrain.Desktop.Tests`: isolated desktop composition, real DevExpress form smoke tests, and DevExpress PDF report tests (8 tests).
- `docs`: product scope, architecture, security, Ollama Modelfile (`docs/ollama/ProjectBrainAnalyst.Modelfile`), and final university report (`docs/NTP-Rapor Dosyası.pdf` & `docs/NTP-Rapor Dosyası.docx`).

## Development workflow

Use a dedicated branch and draft pull request for each coherent change. Never push implementation directly to `main`, rewrite shared history, commit secrets/local databases, or claim verification without actual command and CI evidence.
