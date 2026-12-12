# MVP acceptance matrix

Status: **No feature accepted end to end.** Backend slices are implemented as noted below; acceptance still requires the recorded tests and user-facing manual evidence for each capability.

No F01–F11 capability is complete end to end because the desktop UI does not yet exist. PR #17 merged project-content stores, project workspace use cases, deterministic next actions, transactional activity history, offline and optional approved OpenAI prompt backends, backup/restore core, and onboarding v1 round trips. PR #18 merged recoverable child archival and onboarding v2 tag transfer; PR #19 merged recovery fault hardening. These backend implementations do not constitute user-facing acceptance. DevExpress WinForms 26.1.7 and its local feed are installed, but the available Universal Trial does not authorize creating this application. DevExpress support confirmed on 2026-12-11 that no free student licence is offered; an authorized full licence or separate written authorization is required before UI development.

| ID | Capability | Observable acceptance evidence | Planned phase |
| --- | --- | --- | --- |
| F01 | Multiple projects | Two isolated projects survive restart and archive/recovery | B3 |
| F02 | Dashboard | Phase (explicitly Unknown until the domain phase is persisted and exposed by the application), progress, blockers, recent activity from persisted data, no AI dependency | B3 |
| F03 | Tasks and milestones | CRUD, state transitions, dependency cycle rejection, persistence | B1/B4 |
| F04 | Evidence and verification | Completed and Verified remain distinct; external links not presumed checked | B4/B5 |
| F05 | Knowledge and decisions | Project-scoped searchable records and rationale | B5 |
| F06 | Timeline | Persisted chronological audit of meaningful events | B6 |
| F07 | What's Next | Deterministic explainable suggestions; blockers handled correctly | B4 |
| F08 | Prompt generation | Offline templates, context preview, optional OpenAI, graceful errors | B7/B8 |
| F09 | Onboarding export | Project-only sanitized preview/export and validated import | B9 |
| F10 | Local data and settings | SQLite constraints, migrations, backup/restore, protected API credentials | B2/B10 |
| F11 | Desktop UI | End-to-end workflows in DevExpress WinForms with responsive states | B11 |

## Cross-cutting acceptance
- Security: no committed credentials; untrusted input validation; no unauthorized cross-project inclusion; explicit AI data disclosure.
- Quality: relevant unit and integration tests; green CI; manual acceptance by repository owner.
- Reliability: offline core features; no silent data loss; errors explain recovery options.
- Performance: measure dashboard load on representative hardware/dataset before asserting the provisional 3-second target.

## Evidence record template
For each completed capability, record: PR URL, merged commit, test command, CI run URL, manual test steps and result, limitations, and date. Never mark as passed on the strength of an unchecked checkbox.
