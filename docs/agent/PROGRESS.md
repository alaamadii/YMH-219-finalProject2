# Progress

## Smart Project Intelligence & Local Ollama Analyst (2026-12-18)

- Upgraded `ProjectFolderScanner` and added `GitWorkspaceInspector` to inspect Git branch, recent commits, uncommitted working-tree changes, code modules & extracted symbols, `NotImplementedException`/stub markers, project purpose, setup commands, `[x]`/`[~]`/`[ ]` checklists, Markdown status tables, multilingual sections, source code `TODO`/`FIXME`/`BUG` comments, tech stack, and inferred `ProjectDevelopmentPhase`.
- Added `IProjectIntelligenceAnalyzer` (`OllamaProjectAnalyst`) with structured JSON synthesis (`format: "json"`, `num_ctx: 8192`) for Purpose, Milestones, Done/Current/Blocked/Next tasks (with milestone assignment), and Accepted Decisions, plus secret redaction, SQLite duplicate detection, local model selection, offline Deep Scan fallback, and custom `docs/ollama/ProjectBrainAnalyst.Modelfile`.
- Added DevExpress `ProjectIntelligenceDialog` (`XtraForm` + checkable `GridControl` tabs) wired into Workspace, Dashboard, Board (`Tasks & Milestones`), and Onboarding (`Project Brief`), auto-triggering when linking an empty project folder and syncing Purpose, Lifecycle, Milestones, Tasks, Phase, Decisions, and Architecture notes into SQLite.
- Added automated tests in `ProjectIntelligenceTests.cs` (including code-only projects with zero Markdown); full Release suite passes **193/193** (186 backend + 7 desktop), `dotnet format --verify-no-changes` passes, and `win-x64` publish succeeds.

## DevExpress WinForms 26.1.7 migration (2026-12-18)

- Added `DevExpress.Win`, `DevExpress.Win.BonusSkins`, and `DevExpress.Win.Dialogs` (`26.1.7`) to `src/ProjectBrain.Desktop/ProjectBrain.Desktop.csproj` only; Domain, Application, and Infrastructure remain UI-independent.
- Replaced `ModernControls.cs` with `DevExpressControls.cs` (`DevExpressUiControlFactory : IUiControlFactory`) and synced `UiTheme` with DevExpress `WXI` vector skins (`Darkness` and `Default`) alongside the AxiomNode `ThemePalette`.
- Migrated `MainForm`, `EntryDialog`, all sub-dialogs, and all nine workspace screens (`Workspace`, `Dashboard`, `Projects`, `Tasks & milestones`, `Knowledge & decisions`, `Evidence & timeline`, `Prompt generator`, `Onboarding`, `Backup & settings`) to DevExpress controls (`XtraForm`, `XtraTabControl`, `GridControl`/`GridView`, `AccordionControl`, `BarManager` status bar, `SimpleButton`, `TextEdit`, `MemoEdit`, `ComboBoxEdit`, `ProgressBarControl`, `MarqueeProgressBarControl`, `SplitContainerControl`, `PanelControl`, `LabelControl`, `PictureEdit`, `XtraMessageBox`, and DevExpress file/folder dialogs).
- Verified Release build (0 warnings), full Release tests (**189/189 passed**), `dotnet format --verify-no-changes`, NuGet vulnerability check (0 vulnerable packages), visual screenshot inspection of all 9 pages + Light mode, and `win-x64` publish.

## Approved UI design checkpoint (2026-12-13)

All nine approved files in `docs/ui-design/` were reviewed and mapped in `docs/agent/UI_DESIGN_PLAN.md` before application edits. The standard WinForms shell now has a navigation rail and centralized `UiTheme`; Dashboard/Projects, planning board, knowledge/detail, evidence/timeline, prompt, onboarding, and backup/settings views follow the reference structure while retaining existing services and actions. Independent review found and prompted fixes for implicit task selection, incomplete evidence paging, clipped settings controls, high-contrast pairings, hidden filtered creations, prompt no-task selection, and edit drafts after revision conflicts. The final build/test/publish and interactive visual acceptance evidence should be recorded below after verification.

The visual refinement pass replaces emoji-like marks with native Segoe Fluent Icons (MDL2 fallback), groups and rebalances navigation, refreshes the cool neutral surfaces and action hierarchy, and restructures the first-launch empty state. A focused desktop smoke assertion now checks that all eight navigation entries carry icon images. Release test run: 185/185 passed; `dotnet format --verify-no-changes` passed. Full manual traversal, DPI, keyboard, and accessibility acceptance remains pending.

## Completed

- M0: fetched `origin/main`, confirmed PR #22 merge `ba30825`, created feature branch from clean tree, reconciled documentation and eight migrations. PR #22 verification recorded 172 tests; this cycle's final suite has 180.
- M1: revision-checked development-phase use case, Dashboard, Project Brief, and phase-aware onboarding v3 with v1/v2 import compatibility.
- M2: one real-SQLite two-project lifecycle acceptance test covers tasks, dependencies/cycles, phase, knowledge, decisions, evidence, Completed/Verified, Dashboard/What's Next, local prompt, export/import, restart, backup/restore, and isolation.
- M3: independent review identified and patches fixed checkpoint, foreign-key validation, and backup destination race. Focused regressions passed; manual limits recorded in KNOWN_RISKS.
- M4: Turkish university report and README/roadmap reconciled with code and verified results.
- M5: presentation and live backend demo script prepared.
- M6: independent reviewer confirmed fixes; Release suite 180/180, zero-warning build, formatter, migration-model check and NuGet advisory check passed.

## Active

- M7-M13: standard WinForms desktop project, application-service composition, shell, project/planning/knowledge/evidence/timeline, prompts, onboarding, and recovery screens implemented. The installed DevExpress trial's EULA §1.4 restriction blocks DevExpress integration.
- M14-M16: DPI-aware UI and accessible names added; 185/185 Release tests passed, including five desktop tests; win-x64 publish succeeded and the executable opened a window and closed with exit code 0. Independent review findings on stale project rendering, API-key masking, and refresh behavior were addressed.
- The original four-page university PDF has been reviewed. It requires DevExpress WinForms, C#/Visual Studio 2026, a non-Access database, AI, GitHub history, a written report, screenshots, and a live demo.

## Pending

- Full manual traversal of every desktop dialog, screenshots, Windows ACL, keyboard/high-DPI/screen-reader checks, and clean-machine installation remain pending. DevExpress control initialization and academic compliance remain pending an eligible license and university acceptance.

## Manual acceptance still required

- Genuine product screenshots, high-DPI/keyboard/screen-reader behavior, and clean-machine installation need actual interactive evidence. Trial behavior needs verification only if licensed DevExpress integration becomes possible. Do not infer these from a successful build.
