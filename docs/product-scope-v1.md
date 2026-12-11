# Project Brain Lite — Product Scope v1.0

Status: **Approved requirements baseline** (2026-11-02). Backend implementation is partially delivered; end-to-end product acceptance remains pending. This document states requirements, not implementation status.

Official title: **Yapay Zekâ Destekli Yazılım Projesi Bilgi ve Geliştirici Oryantasyon Sistemi**

## Vision and audience
A secure, local-first Windows desktop workspace for individual software engineers handling multiple projects. Users should quickly understand each project's phase, completed and verified work, blockers, next actions, and technical context, without re-analyzing the entire project with AI on each launch.

## Product principles
1. **Local-first:** core project data and deterministic summaries work without an internet connection.
2. **Truthful status:** distinguish user-reported completion, evidence references, and actually verified outcomes. No fabricated percentages, verification, or recommendations.
3. **Project boundaries:** every record, query, export, and AI context selection must be scoped to one project.
4. **Explicit disclosure:** preview and approve data sent to OpenAI or exported to others; secrets screening is defense-in-depth, not a guarantee.
5. **Progressive disclosure:** simple dashboard first; detailed tasks, decisions, evidence, and history one level deeper.
6. **Reviewable delivery:** feature branches, PRs, automated checks, manual acceptance, user merges.

## Target platform
C# / .NET 10; Windows Forms + DevExpress UI; SQLite with EF Core; OpenAI API for optional prompt enhancement. No REST server is needed for MVP. Never require OpenAI for normal project management or deterministic next-step suggestions.

## MVP functional requirements and acceptance criteria

### F01 — Multi-project workspace
- Create, edit, archive, search, and switch projects.
- **Accept:** two projects coexist, remain separate after restart, and archived projects can be viewed/recovered without deleting their data.

### F02 — Project overview and status
- Display phase, milestone progress, blockers, last update, recent activity, completed and verified counts.
- **Accept:** dashboard is generated from persisted records without OpenAI; missing evidence displays Unknown/Unverified; no fake completion metrics.

### F03 — Milestones and tasks
- Manage tasks, priority, status, milestones, blockers, and optional task dependencies.
- **Accept:** create/update/reopen/archive workflows persist; invalid state transitions and dependency cycles are rejected; progress rules are documented and tested.

### F04 — Verification and evidence
- Distinguish Planned, In Progress, Blocked, Completed, and Verified; attach commit, PR, test, or document references.
- **Accept:** Completed is not silently treated as Verified; external URLs are references until checked, and the UI identifies whether evidence was actually validated.

### F05 — Knowledge and technical decisions
- Store searchable project knowledge, architecture/setup notes, decisions, alternatives, rationale, and consequences.
- **Accept:** entries belong to a project, are editable, and appear in relevant context summaries.

### F06 — Activity timeline and persistent memory
- Keep a chronological history of meaningful changes, decisions, blockers, and evidence.
- **Accept:** restart retains the timeline; events accurately reflect persisted actions and are not invented by AI.

### F07 — What's Next
- Deterministic suggestions based on task priority, blockers, dependencies, and milestone state.
- **Accept:** suggestions explain their basis; blocked work is not suggested as immediately actionable unless the action resolves the blocker; no AI call required.

### F08 — Prompt generator
- Select tasks, select prompt type (bug fix, feature, refactor, test), inspect relevant context, generate/edit/copy prompt; optional OpenAI enhancement.
- **Accept:** local template mode works offline; user approves context before network transmission; missing key, timeout, cancellation, or rate limit does not lose draft; AI output never claims execution.

### F09 — Project brief and developer onboarding
- Generate project-specific summary of purpose, stack, architecture, current phase, important decisions, setup, and next tasks.
- **Accept:** preview and sanitize export; exclude unrelated projects, credentials, personal settings; validate and safely import a package into a separate local workspace.

### F10 — Persistence and settings
- SQLite/EF Core migrations, reliable transactions, backup/restore, local settings and secret storage.
- **Accept:** referential integrity enforced; data survives restart; backup restores correctly; migration failures do not silently destroy data.

### F11 — Desktop experience
- Professional DevExpress WinForms UI, keyboard-friendly navigation, useful empty/error/loading states, nonblocking long operations.
- **Accept:** core end-to-end journey works in the actual desktop app, not only unit tests.

## Security requirements (apply throughout)
- Validate input and constrain lengths and formats; parameterized queries; safe file paths and import size limits.
- Store API keys via Windows-protected credential storage, never in repository, ordinary SQLite records, logs, or exports.
- Preview external AI requests and exports, minimize data sent, warn on detected secrets and require explicit confirmation.
- Treat repository files, imported packages, and AI outputs as untrusted content; never execute them automatically.
- Scope all data reads/writes/exports to the selected project. Local-only MVP does not claim to provide multi-user authorization.
- Use bounded requests, timeouts, cancellation, redacted errors, and dependency vulnerability checks.
- SQLite is not encrypted by default; don't claim at-rest database encryption without implementing it.

## Nonfunctional acceptance
- Core workflows offline; no cloud upload or telemetry by default.
- Responsive WinForms UI; no network calls on UI thread.
- Target dashboard load <3 seconds for a representative local dataset on the development machine; measure and document benchmark before claiming pass.
- Automated unit and SQLite integration tests for critical flows; green CI and manual verification for PR acceptance.
- Never expose personal information in collaborator export without explicit opt-in.

## Excluded from MVP
- Team accounts, invitations, permissions, cloud synchronization, and live collaboration.
- Autonomous AI coding agents, automatic repository edits, and continuous file monitoring.
- Automatic GitHub sync or comprehensive repository scanning.
- Public REST API server and enterprise administration.

## Later options (not commitments)
- Safe, opt-in local repository metadata discovery.
- Read-only GitHub integration.
- Team collaboration with server-enforced per-project authorization and audited access.

## User journeys for release acceptance
1. Create two projects, document their work, switch between them, restart, and recover all state.
2. Complete a task, add evidence, verify it, and see accurate dashboard and next actions.
3. Select tasks, review context, generate an offline prompt, optionally enhance it via OpenAI, and recover gracefully from network failure.
4. Export one sanitized onboarding package, inspect it, import into another workspace, and confirm no other project or credential leaked.
5. Backup, modify, and restore a project database without silent data loss.

## Delivery
Each PR declares scope, out-of-scope, tests, risks, and manual acceptance steps. User reviews and merges. No implementation phase is considered complete based solely on source files existing.

## Implementation order
B0 foundation/CI → B1 domain → B2 persistence → B3 project dashboard → B4 tasks/next actions → B5 knowledge/evidence → B6 timeline → B7 prompt templates → B8 OpenAI integration → B9 onboarding/export → B10 hardening/backup → B11 UI integration and acceptance.

This document defines intended behavior, **not** a claim that any feature is implemented.
