# Approved UI design: architecture review and implementation plan

Reviewed 2026-12-13: every file in `docs/ui-design/`: `design-system.md`, `dashboard.md`, `projects.md`, `tasks-milestones.md`, `knowledge-decisions.md`, `evidence-timeline.md`, `prompt-generator.md`, `onboarding.md`, and `backup-settings.md`. These contain eight 1440 x 900 CSS-like visual references and six dialog/state flows. They are visual specifications, not code to embed. Implement with native WinForms and responsive layout containers. Do not edit the approved reference files. Standard WinForms is the authorized application stack; DevExpress remains an unmet academic criterion until suitable licensing is obtained.

## Architecture boundary

`ProjectBrain.Desktop` owns the composition root (`DesktopServices`), `MainForm`, and dialogs. `MainForm` delegates to the Application services; Domain rules and Infrastructure SQLite/credentials/recovery remain independent of presentation. `SelectedProjectId` in `MainForm` is the central project context and `IsCurrent` protects asynchronous views from rendering a previous project. Keep the existing revision checks, validation, database paths, project isolation, security checks, and recovery guarantees. No visual component should access SQLite or implement business rules directly.

## Screen-to-code map

| Approved reference | Current form and service | Required visual treatment and preserved workflows |
| --- | --- | --- |
| Dashboard | `MainForm.Projects.cs:ShowDashboardAsync`; `Dashboard.GetAsync` | Project summary, phase/progress, active/completed/verified/blocker tiles, next action, focus list, recent activity. Keep real dashboard read model and project-scoped links. |
| Projects | `ShowProjectsAsync`, `CreateProjectAsync`; `Projects` and `Phases` services | Search, All/Active/Archived views, project cards, create/open/edit/lifecycle/phase/archive/restore. Central selector remains authoritative. |
| Tasks & milestones | `MainForm.Planning.cs:ShowPlanningAsync`; `Planning`, `Archive` | Milestone section and status board with search/status/priority/milestone filters. Keep create/edit/status/due date/priority/blocker/dependency/assignment/archive/restore. Completed and Verified stay distinct. |
| Knowledge & decisions | `MainForm.Knowledge.cs:ShowKnowledgeAsync`; `Knowledge`, `Archive` | Searchable library and detail pane; keep knowledge and decision create/edit/status/tags/archive/restore. |
| Evidence & timeline | `ShowEvidenceAsync`; `Knowledge.ListEvidenceAsync/AddEvidenceAsync`, `Activity.ListAsync`, `Archive` | Evidence references and timeline sections; keep add/open/archive/restore. A reference never automatically verifies a task. |
| Prompt generator | `MainForm.Tools.cs:ShowPromptsAsync`; `OfflinePromptGenerator`, `AiEnhancer` | Task selector, prompt type, instructions, editable offline preview, copy, separate OpenAI review. Preserve redaction and explicit external consent. |
| Onboarding | `ShowOnboardingAsync`; brief, export codec, import services | Brief preview/regenerate, export review, import validation and independent new identity. Preserve sanitization and limits. |
| Backup & settings | `ShowSettingsAsync`; `Recovery`, `CredentialStore`, database path | Real local data path, backup, selected-file restore review, safety backup warning, masked API key management. Preserve restore validation and failure safety. |

## Dialog and state map

`design-system.md` flow 1 maps to guided project creation (`EntryDialog` specialization). Flow 2 maps to task detail and explicit Completed-to-Verified confirmation with related evidence. Flow 3 maps to a focused OpenAI disclosure dialog showing the exact data to send and offline/cancel choices. Flow 4 maps to backup selection and restore confirmation. Flow 5 maps to the first-launch no-project state with Create and Import actions. Flow 6 maps to readable dependency-cycle and revision-conflict feedback with a recovery action. Retain all existing dialogs: project edit/lifecycle/phase, milestone/task create/edit/status/priority/dependency/assignment/blocker, knowledge/decision create/edit/status/tags, evidence add/type/task, archive/restore choices, key management, import/export/file pickers, and destructive confirmations. Loading, empty, error, archived, offline, validation, and stale-project states require distinct text.

## Centralized native design system

- Reference palette: deep navy, restrained amber, cool light canvas, white surfaces, muted text, success/danger states, and subtle neutral borders. Centralize color, font, spacing, and control sizing tokens in the Desktop presentation project.
- Use Inter only if installed, otherwise Segoe UI; maintain heading/body/caption hierarchy. Use a regular 8 px spacing rhythm and 40 px or larger primary action targets. Use text and icons with status color, never color alone.
- Use the native Segoe Fluent Icons font for recognizable vector-like navigation and action icons, falling back to Segoe MDL2 Assets. Keep iconography consistent and avoid emoji or text-symbol substitutes.
- Reuse a 244 px reference navigation rail, workspace header/project selector, breadcrumb/page heading/subtitle, optional primary action, status/notification region, section/card, metric tile, status badge, search/filter row, empty/loading/error panel, accessible button, and consistent dialog footer.
- Implement with native `Panel`, `TableLayoutPanel`, `FlowLayoutPanel`, `Label`, `Button`, `TextBox`, `ComboBox`, `DataGridView`, `RichTextBox`, and `Form`. Translate reference dimensions into docked/anchored flexible layout, not absolute 1440 x 900 positioning.
- Set `AutoScaleMode.Dpi`, practical minimum sizes, overflow/stacking for narrow windows, logical tab order, `AccessibleName` and descriptions, visible focus, Enter/Escape dialog behavior, readable contrast, and keyboard access to every action.

## Phased implementation and gates

1. **Foundation and shell:** tokens/components, navigation rail/header, central project context, status/notification, first-launch/loading/error states. Verify startup, project switching, keyboard order and DPI layout.
2. **Dashboard and projects:** structured overview, project search/filter/cards, guided create/edit, phase/lifecycle/archive/restore. Verify real SQLite persistence and project isolation.
3. **Planning:** milestone section, task status board/detail/verification, filters and all existing actions. Verify cycle feedback and Completed versus Verified.
4. **Knowledge and evidence:** library/detail, decisions/tags, evidence references/timeline. Verify project-scoped reads and no implicit verification.
5. **Prompts, onboarding, backup:** offline prompt and preview, specific AI disclosure, brief/export/import, backup/restore/settings. Verify no-key operation, consent/redaction, independent import and failed-restore safety. Do not call the real OpenAI API.
6. **Quality and delivery:** focused presentation tests, full Release tests after integration, real desktop interaction where possible, executable publish, real screenshots, and academic/delivery document updates. Record manual checks and DevExpress criterion honestly.

At every phase preserve all current business operations, revision checks, database writes, validation, security constraints, and project-scoping behavior. A static reference image is not a reason to remove an existing action.
