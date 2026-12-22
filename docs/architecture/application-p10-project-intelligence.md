# P10 — Smart Project Intelligence (Token-Budgeted Deep Scan + Documentation Health Audit + Local Ollama Analyst)

## Purpose
Enable Project Brain Lite to understand where a developer stands in any linked local repository—even when documentation is sparse or incomplete—without exceeding local LLM token limits or leaking secrets, and sync structured facts across **Purpose, Milestones, Tasks, Decisions, Knowledge Notes, and AI Code Prompts**.

## Architecture

1. **Deep Architectural & Structural Scanner (`ProjectBrain.Application.Folders`)**
   - `GitWorkspaceInspector`: reads current Git branch, last 15 commits, and uncommitted changes safely (stopping ancestor `.git` walks before `UserProfile`/`Temp`).
   - `ProjectFolderScanner`: extracts Markdown checkboxes/tables/multilingual sections, `TODO`/`FIXME`/`BUG`, `NotImplementedException` stubs, code modules & symbols, **Data Entities** (Prisma `model`, EF Core `DbSet<T>`, SQL `CREATE TABLE`), **API Endpoints** (Next.js App Router `app/api/**/route.ts`, ASP.NET `[Http*]`/`Map*`, Express routes), **Entry Points** (`Program.cs`, `MainForm.cs`, `Dockerfile`, `app/layout.tsx`), tech stack, and setup hints.
2. **Documentation Completeness Auditor (`DocumentationHealthAuditor`)**
   - Audits `README.md`, `docs/architecture.md`, `docs/TASKS.md`, `docs/DECISIONS.md`, and scans every Markdown file under `docs/` for stub/empty files (`< 70` prose chars) or unresolved placeholders (`TBD`, `TODO`, `WIP`, `coming soon`).
   - Produces a `0–100%` `Score`, `UnderstandingConfidence` (`Low` / `Medium` / `High`), explicit `Gaps` naming exact missing/incomplete files, a clear user-facing `SummaryWarning`, and a copy-ready `DocCompletionPrompt` grounded in the discovered code modules, entities, and routes.
3. **Token-Budget Compression Engine (`TokenBudgetDossierBuilder`)**
   - Compresses repositories with thousands of files into a strict `~2,200`-token prompt budget (reserving `~1,800` tokens for system prompt + structured JSON inside a `4,096`-token local Ollama context window).
   - Packs 5 prioritized signal tiers (Core Identity & Doc Health → Entities/APIs/Modules → Git & Existing DB Tasks → Checklists/Stubs/TODOs → Trimmed Doc Excerpts) and reports exact `TokenBudgetStats`.
4. **Structured Local Ollama Analyst (`OllamaProjectAnalyst` + `docs/ollama/ProjectBrainAnalyst.Modelfile`)**
   - Opens `ProjectIntelligenceDialog` instantaneously (< 200 ms) with deterministic Deep Scan results and offers async `Enhance with Ollama` (`format: "json"`, `temperature: 0.1`, secret redaction via `SecretRiskRedactor`, automatic offline fallback).
   - Synthesizes **Purpose, Executive Summary, Development Phase, Milestones, Tasks (Next/Current/Done/Blocked with `ImplementationHint`), Accepted Decisions, and structured Knowledge Notes**.
5. **DevExpress Presentation & Code Prompt Flow (`ProjectIntelligenceDialog`, `MainForm.Workspace.cs`, `MainForm.Projects.cs`)**
   - Surfaces **Documentation Health** badges & amber/red warning banners in Workspace, Overview, and Smart Project Intelligence with a 1-click **Copy doc-completion prompt** button.
   - Displays **Token Budget** compression stats, adds a checkable **Knowledge** sync tab, and provides a 1-click **Generate code prompt** handoff from any task straight into the **AI Prompt Workspace**.

## Domain Invariants Preserved
- **Completed != Verified:** AI and folder sync never auto-verify tasks; completed items are recorded as `Completed` and require explicit developer verification.
- **No silent mutations to linked repos:** External repositories are read-only; doc-completion prompts are copied cleanly to the clipboard rather than overwriting repository files.
- **UI independence:** `Domain`, `Application`, and `Infrastructure` contain zero WinForms or DevExpress references.
