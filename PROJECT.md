# Project Brain Lite

## Phase 01 — Manual-first, AI-assisted project and task management

Start with **Create project**. Give the project a name and an optional description. Use **Projects** to open or edit it and **Manage tasks** to plan work. SQLite stores the records locally. The last selection is remembered separately. These workflows require no repository, Git, network connection or running model.

Folder linking opts a project into repository context. **Pause scanning** keeps the link while disabling folder discovery and indexing for that project. **Resume scanning** restores access. Analysis and sync require explicit actions. Missing or unreadable folder metadata leaves the saved project accessible.

AI integration remains a required university deliverable. Demonstrate it with a manual task in **Prompt generator**, then explicitly choose an installed Ollama model for refinement or review and approve an OpenAI request. Offline draft generation alone does not demonstrate model inference.

Keep C# and .NET 10, DevExpress WinForms, Domain/Application/Infrastructure/Desktop boundaries, EF Core and existing SQLite migrations.

## Phase 02 — Manual project setup

- [x] Create or edit a project through Basic information, Technical details, Scope, Current status and an editable Review & save step.
- [x] Require only a name. Check optional dates and preserve existing phase transition rules on edits.
- [x] Keep edits in memory until Save. Cancel discards the draft. Reopen saved information under Workspace → Project Details.
- [x] Store structured details in the nullable SetupJson column added by migration 9. Existing projects start with empty details. Name, description and phase remain authoritative in their existing columns.
- [x] Verify validation, navigation, restart, isolation, upgrade and concurrency behavior.

## Phase 03 — Tasks, Kanban and milestones

- [x] Create and edit tasks, set priority, start date, deadline, hours and notes. Enter subtasks one per line and toggle them in task details. Archive is reversible deletion.
- [x] Manage dependencies and milestone assignments. Milestone progress counts Completed and Verified linked tasks, excluding archived tasks. An empty milestone shows 0%.
- [x] Drag planned work between Backlog and To Do. Existing planned tasks start in To Do. Done groups Completed and Verified, with verification remaining explicit.
- [x] Switch between Kanban and the sortable, filterable, groupable task list. Review overdue work and blockers.
- [x] Persist optional task metadata in migration 10 and expose it through TaskSnapshot. Verify board changes, restart-safe reads, project isolation, timeline and dashboard integration.

## Phase 04 — Manual project memory

- [x] Use Memory Center → Quick Add Memory to create offline entries. Search text or tag:name, filter grid columns, pin entries, archive and restore.
- [x] Link an entry to a project task and milestone. Link problems to solutions and mark resolution explicitly. Archived solutions reopen linked problems until restored.
- [x] Keep decisions in the existing decision store with rationale, alternatives, consequences and status. Use the Decisions tab for status changes.
- [x] Show recent memories and open problems on the dashboard and related entries in task details.
- [x] Migration 11 adds nullable metadata to knowledge and decisions. KnowledgeWorkspaceService exposes typed reads, filtering and revision-checked writes.
- [x] Test isolated persistence, stale edits, filtering, restoration and the desktop quick-add workflow.

## Phase 05 — Offline Project Analyzer

- [x] Use Project Analyzer → Analyze / Refresh to read local SQLite data. Open record or double-click a finding for a read-only preview.
- [x] Show dashboard health and overdue counts, task completion, verification, known outstanding hours, missing estimates, milestone progress and open problems.
- [x] Rank eligible tasks, urgent milestones, open problems and project schedule reviews. Keep one action per record. Flag unfinished prerequisites and deadlines from today through seven days ahead.
- [x] Test risk thresholds, calendar boundaries, dependency ordering, archive handling, isolation, pagination and desktop refresh.

**Scoring.** Start at 100 and floor at zero. Subtract 8 per overdue task (cap 32), 10 per blocked task (30), 8 per overdue milestone (16), 25 per critical open problem (50), and 4 per other open problem (12). Planned or active projects lose 15 for a missed project deadline and 10 after 14 local calendar days without activity while work or problems remain. Penalties stack. Risk is Low at 80–100, Medium at 60–79, High at 40–59 and Critical below 40. Archived projects and projects without tasks, milestones, open problems or an applicable deadline are unrated.

**Progress.** Completed and verified tasks count as finished. No tasks means no completion percentage. Hours sum estimates on unfinished tasks only. Unestimated tasks are counted separately. Archived items are excluded. Due today is not overdue. The analyzer reads every planning page and never writes a result to the database.

## Phase 06 — AI Assistant and Smart Prompt Generator

- [x] Build up to 8,000 characters of project context from local setup, tasks, milestones, memory, decisions, open problems and offline analysis. Prioritize selected tasks, relevance, pins and recent updates. No folder is required.
- [x] Open AI Assistant → Test connection to list local Ollama models. Ask a question or use one of six quick actions. Cancel or retry failed requests. OpenAI requires explicit review before sending. Review redacted material for sensitive details.
- [x] Keep up to 20 turns per project in the current session. Include the last two in follow-up questions. Save a selected reply only after confirmation as an unverified development session memory.
- [x] Use Prompt Generator offline to select context and an objective or task, then edit and copy a Codex, ChatGPT or session handoff draft. AI refinement is optional.
- [x] Test isolation, consent, prompt content, provider failure, cancellation, timeout, memory saving and desktop navigation. A separate local Ollama API check with qwen2.5:1.5b identified BLUE-42 from a synthetic blocked task.

## Phase 07 — DevExpress desktop usability

- [x] Group the collapsible sidebar, retain the project explorer and saved theme, and expose Tasks, Kanban, Milestones and Reports through existing screens.
- [x] Show five project KPIs, a DevExpress task distribution chart, upcoming deadlines, recommendations, memories and creation shortcuts.
- [x] Improve palette contrast, grid hints, dialog sizing, task actions, risk labels, prompt selection and assistant conversation layout.
- [x] Support Ctrl+B for navigation, Ctrl+L for projects, F5 for refresh and Ctrl+Enter to send a question.
- [x] Run desktop smoke tests with PerMonitorV2, inspect 1366×768 and 1920×1080 renders and verify local conversation against synthetic data. Set PROJECTBRAIN_LIVE_UI=1 to include the optional qwen2.5:1.5b check and PROJECTBRAIN_UI_CAPTURE to a screenshot directory.
- [ ] Manually verify physical Kanban dragging and moving windows between monitors with different DPI settings.

## Phase 08 — QA and university acceptance

Verified locally on Windows on 2026-12-21 against the four-page course brief in `../the final project.pdf`. All QA data came from temporary profiles. No changes to the student's database, university report, presentation or remote repository.

- [x] Release solution build with zero warnings/errors. All 224 application and 10 desktop tests passed, zero skipped, with `PROJECTBRAIN_LIVE_UI=1`. Formatting verification passed after whitespace corrections. NuGet found no known vulnerable direct or transitive packages in the six solution projects. A pattern check of repository text found test fixtures only. This does not establish that all historical commits are secret-free.
- [x] Published locally using LocalWin64, framework-dependent on the .NET 10 Windows Desktop Runtime. Keep the complete `src/ProjectBrain.Desktop/bin/Release/net10.0-windows/win-x64/publish/` directory together. The executable responded and exited normally twice on the same fresh QA profile. For isolated testing, launch with `--qa-profile` followed by a new 32-digit hexadecimal GUID, then reuse the ID to reopen. Normal launch uses the existing profile.
- [x] Fixed theme persistence across forms, cleared stale prompt and assistant state on restore, scoped pool clearing to the affected database, and added a Windows file access check before WAL cleanup. All 15 recovery cases passed, including a reproduced open-handle conflict and successful retry after release. The original intermittent lock's precise cause remains unconfirmed. Close other instances before restoring. The file probe cannot prevent another process opening the database afterward.
- [x] UniversityDemoTests used real services and temporary SQLite to create, edit, archive and restore Campus library, isolate another project, complete a prerequisite, block a dependent task, record a decision, generate offline handoff context, ask local Ollama about LIB-42 and explicitly save its answer. Backed up, added rehearsal work, restored, reopened, checked progress and exported PDF. Independent PDF text inspection found both expected tasks and LIB-42, with neither unrelated project nor discarded work. Separate WinForms tests exercised the wizard, project switching, list/board, dashboard, analyzer, dialogs, theme reload, live chat, PDF and screenshots.
- [x] Inspected disposal of page controls, HTTP clients and SQLite contexts, UI cancellation and error handling. Offline drafting and simulated provider failures passed. Physical network disconnection, extended resource profiling and live cloud calls were not tested.

### Course rubric evidence and Phase 09 gaps

Weights are from section 7, not awarded marks. The explicit AI requirement in section 2.5 and the rubric take precedence over the inconsistent optional wording in section 5.

| Category | Weight | Evidence and limits |
| --- | ---: | --- |
| Functionality | 25 | C# WinForms, input checks, warnings, project/task/milestone and memory workflows, reversible archive/delete, linked solutions and decisions, dashboard and risk rules. PlanningBoardTests, MemoryCenterTests, ProjectAnalyzerTests and desktop tests. Optional reporting demonstrated by PDF. |
| OOP and quality | 20 | SoftwareProject encapsulates state with private setters and validated methods. MainForm inherits XtraForm. IAiPromptEnhancer dispatches to Ollama/OpenAI implementations. Generic lists, dictionaries and paged reads, exception handling and separate domain, application, persistence and UI layers. |
| Database | 15 | EF Core SQLite, 11 migrations, 17 foreign-key mappings in the clean profile. Integrity check returned ok and no FK violations. Upgrade, stale revision, concurrent initialization, backup, rollback and busy WAL cases exercised. |
| DevExpress | 10 | XtraForm, GridControl, AccordionControl, SparklineEdit and native editors. PerMonitorV2 gallery at 1366×768 and 1920×1080. Verify physical drag/drop, cross-monitor scaling and projector readability manually. |
| GitHub | 10 | GitHub origin, 164 local commits across 12 dates, README with build/run and technology notes. Current changes are local. Update the folder-first README, confirm account and instructor access, and ensure the final repository includes all source after authorization. |
| Written report | 10 | Turkish draft exists. Confirm cover name, number and title, purpose, technologies, current ER diagram, UML or class explanations, screenshots, challenges/solutions, conclusion, sources and repository link. Disclose AI development assistance and in-app inference. |
| Live presentation | 10 | Turkish outline and demo script exist. Rehearse the manual workflow, architecture, database and OOP explanation, actual AI request and report export on the presentation machine. |
| Mandatory AI | +10 | Live Ollama qwen2.5:1.5b returned the synthetic project name through WinForms and the correct blocker through the service. No cloud credentials required. |

- [ ] Confirm individual authorship, class topic registration (maximum three students per topic), Visual Studio 2026 workflow, DevExpress license/trial validity and clean-machine runtime availability. CLI verification alone cannot establish these requirements.
- [ ] Rehearse physical Kanban dragging, monitor changes and final presentation. Complete the GitHub and report checks above before submission.

## Historical implementation notes
The earlier development cycle builds on merged PR #22 (`ba30825`) on `feat/backend-completion-20261213`. Backend integration, security verification, and the DevExpress WinForms desktop presentation are implemented locally. All nine desktop screens and dialogs now run on genuine DevExpress 26.1.7 controls (`XtraForm`, `XtraTabControl`, `GridControl`/`GridView`, `AccordionControl`, `BarManager` status bar, `SimpleButton`, `TextEdit`, `MemoEdit`, `ComboBoxEdit`, `ProgressBarControl`, `MarqueeProgressBarControl`, `SplitContainerControl`, `PanelControl`, `LabelControl`, `XtraMessageBox`, and DevExpress file/folder dialogs) behind the extensible `IUiControlFactory` and `UiTheme` design system (`WXI` vector skin with Dark/Light switching). Domain, Application, and Infrastructure remain free of UI and DevExpress references.

Release tests pass 193/193 (186 backend including code-only & Ollama structured JSON Project Intelligence tests, 7 desktop including DevExpress control assertions and full 9-page + Dark/Light traversal); `dotnet format --verify-no-changes` and NuGet vulnerability audits pass with zero warnings; the Windows `win-x64` publish produces `ProjectBrain.Desktop.exe`. The first eight migrations remain unchanged. Smart Project Intelligence (`ProjectFolderScanner` + `GitWorkspaceInspector` + `OllamaProjectAnalyst` + `ProjectIntelligenceDialog` + `docs/ollama/ProjectBrainAnalyst.Modelfile`) inspects code modules, symbols, stubs, Git history, and Markdown docs to extract Purpose, Milestones, Done/Current/Blocked/Next tasks, inferred phase, setup commands, and accepted decisions from any linked folder (even without Markdown docs) with one-click SQLite sync. Manual keyboard/high-DPI/clean-machine acceptance and student report cover details remain pending before final academic submission.

See [execution plan](docs/agent/EXECUTION_PLAN.md), [progress](docs/agent/PROGRESS.md), and [handoff](docs/agent/HANDOFF.md). Existing architecture, security, and product documents remain under `docs/`.
