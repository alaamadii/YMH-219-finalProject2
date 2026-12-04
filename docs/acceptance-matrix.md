# MVP acceptance matrix

Status: **Not implemented / not verified** unless supported by a merged implementation PR and recorded test evidence.

No F01–F11 capability is complete end to end because the desktop UI does not yet exist. Merged backend evidence includes P1 domain rules and the hardened project/task P2 foundation through PR #15. The locally verified branch adds project-content stores, project workspace use cases, deterministic next actions, transactional activity history, offline and optional approved OpenAI prompts, backup/restore core, and onboarding round trips, but it does not make a capability accepted until its PR is merged and the user-facing journey exists.

| ID | Capability | Observable acceptance evidence | Planned phase |
| --- | --- | --- | --- |
| F01 | Multiple projects | Two isolated projects survive restart and archive/recovery | B3 |
| F02 | Dashboard | Phase, progress, blockers, recent activity from persisted data, no AI dependency | B3 |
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
