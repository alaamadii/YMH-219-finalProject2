# Application Slice P10 — Smart Project Intelligence & Local Ollama Analyst

## Purpose

When a developer links an existing repository folder to Project Brain Lite, the application should understand where the project currently stands—what is **Done**, what is **Current / In Progress**, what is **Blocked / Risky**, what should happen **Next**, which **Development Phase** applies, and what **Technical Decisions** have already been made—and allow syncing those structured findings cleanly into SQLite without duplicates.

## Architectural Decision: Structured Dossier + Local Ollama JSON vs. Model Fine-Tuning

Instead of fine-tuning (retraining) local LLM weights—which is slow, requires GPU datasets, and cannot teach static weights about unseen repositories—Project Brain Lite uses a **3-layer grounded intelligence pipeline**:

1. **Layer 1 — Deterministic Deep Workspace & Git Scanner (`ProjectFolderScanner`, `GitWorkspaceInspector`)**
   - **Git awareness:** Safely invokes `git` (no shell interpolation, 2.5s timeout, graceful fallback when unavailable) to read the current branch, the last 15 commits (recent completed momentum), and uncommitted modified/untracked files (`git status --porcelain` — active in-progress work).
   - **Deep Markdown & table parsing:** Extracts `[x]` completed tasks, `[~]`/`[/]` in-progress tasks, `[ ]` next tasks, pipe-delimited Markdown status tables (`Complete`, `In Progress`, `Blocked`, `Pending`), and multilingual headings (`Completed`, `Active`, `Blockers`, `Decisions`, `Next`, Arabic & Turkish equivalents).
   - **Source code, modules & stub signals:** Scans up to 90 source files (`.cs`, `.ts`, `.tsx`, `.js`, `.py`, `.java`, `.go`, `.rs`, `.cpp`, `.sql`, `.dart`, etc.) to group files into real **Code Modules** (`CodeModuleSummary`), extract key classes/interfaces/functions, detect `NotImplementedException` / stub markers (`CodeStubs`), and detect `TODO`, `FIXME`, `BUG`, and `HACK` annotations.
   - **Purpose, tech-stack, setup & phase inference:** Extracts project purpose from `README.md`, `package.json`, or detected modules; infers setup commands (`SetupHint`, e.g., `dotnet restore && dotnet build`, `npm install`, `pip install -r requirements.txt`); detects frameworks/databases/test suites; and infers `ProjectDevelopmentPhase` (`Requirements`, `Design`, `Implementation`, `Testing`).

2. **Layer 2 — Structured Local Ollama Analyst (`IProjectIntelligenceAnalyzer`, `OllamaProjectAnalyst`)**
   - Lists locally installed Ollama models from `http://127.0.0.1:11434/api/tags` (excluding cloud models) and prioritizes the custom `project-brain-analyst` profile if created from `docs/ollama/ProjectBrainAnalyst.Modelfile`.
   - Builds a bounded, **secret-redacted** Project Intelligence Dossier containing the tech stack, Git branch/commits/uncommitted changes, existing tracked SQLite tasks (to avoid duplicates), deterministic signals, and top prioritized Markdown excerpts.
   - Calls Ollama `/api/chat` with `format: "json"`, `temperature: 0.1`, and `num_ctx: 8192` to synthesize an executive status summary, recommended phase, categorized tasks (`next`, `current`, `completed`, `blocked`), and technical decisions.
   - Merges Ollama's structured items with grounded deterministic findings, deduplicates against existing SQLite tasks (`AlreadyTracked = true`), and **falls back cleanly** to Offline Deep Scan whenever Ollama is unavailable or returns invalid JSON.

3. **Layer 3 — DevExpress Review & Sync UI (`ProjectIntelligenceDialog`)**
   - Presents editable **Project Purpose / Description**, **Executive Summary**, tech-stack/Git badges, recommended development phase toggle, local Ollama model picker, and categorized checkable DevExpress `GridControl` tabs (**Milestones**, **Next tasks**, **Current**, **Done**, **Blocked**, **Decisions**).
   - Auto-triggers when opening/linking a folder with zero tracked tasks/milestones, and is accessible in one click from **Workspace**, **Overview (Dashboard)**, **Board (Tasks & Milestones)**, and **Onboarding (Project Brief)**.
   - Applying selected items uses existing `ProjectWorkspaceService`, `PlanningWorkspaceService`, `ProjectDevelopmentPhaseService`, and `KnowledgeWorkspaceService` rules:
     - Updates project `Description` (Purpose) and transitions `Planned -> Active` lifecycle so **Project Brief** and **Projects** cards immediately reflect real project context.
     - Creates selected **Milestones** (`Planned`, `InProgress`, or `Completed`) and links created **Tasks** to their matching milestone.
     - `Next` tasks are created as `Planned`; `Current` transition `Planned -> InProgress`; `Completed` transition `Planned -> InProgress -> Completed` (never auto-`Verified`; `Completed != Verified` remains strictly enforced); `Blocked` transition `Planned -> Blocked` with an explicit blocker reason.
     - Records adopted **Technical Decisions** as `Accepted` so **Project Brief** surfaces them under `## Important decisions`, and passes detected folder `SetupHint` commands to `ProjectBriefGenerator` for `## Setup`.

## Custom Local Ollama Modelfile

`docs/ollama/ProjectBrainAnalyst.Modelfile` provides a zero-training specialization built on top of `qwen2.5-coder:1.5b` (or upgradeable to `qwen2.5-coder:3b` / `7b`):

```powershell
ollama create project-brain-analyst -f docs/ollama/ProjectBrainAnalyst.Modelfile
```

Users can switch models at any time in **Backup & Settings** or directly inside the **Smart Project Intelligence** dialog.
