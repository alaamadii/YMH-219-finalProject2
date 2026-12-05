# PR roadmap and delivery tracking

This tracker complements the [MVP master plan](../mvp-delivery-plan.md) and [acceptance matrix](../acceptance-matrix.md). **Do not mark implementation complete until the PR is merged and acceptance evidence is recorded.**

| Work package | Scope | Dependency | Status / evidence |
| --- | --- | --- | --- |
| P0.2 | Solution and tests | none | Merged [PR #1](https://github.com/alaamadii/theProbrain/pull/1) |
| P0.4 | Approved scope and documentation | P0.2 | Merged [PR #2](https://github.com/alaamadii/theProbrain/pull/2), reconciled by [PR #3](https://github.com/alaamadii/theProbrain/pull/3) |
| P1.1 | Project aggregate and tests | P0 | Merged [PR #4](https://github.com/alaamadii/theProbrain/pull/4) |
| P0.1 | Environment/DevExpress verification | P0 | Blocked: no installation/licence evidence found on the development machine on 2026-12-03 |
| P0.3 | PR template, formatting and CI hardening | P0 | Merged [PR #15](https://github.com/alaamadii/theProbrain/pull/15); verification check passed |
| P1.2 | Milestones/tasks/dependencies | P1.1 | Merged [PR #6](https://github.com/alaamadii/theProbrain/pull/6); audited with added graph regressions |
| P1.3 | Knowledge/decisions/evidence domain | P1.2 | Merged [PR #7](https://github.com/alaamadii/theProbrain/pull/7); persistence remains pending |
| P1.4 | Domain rules, progress, UML review | P1.3 | Merged [PR #8](https://github.com/alaamadii/theProbrain/pull/8); development phase remains deferred |
| P2.1 | Database schema and mappings | P1 | Merged [PR #9](https://github.com/alaamadii/theProbrain/pull/9); hardened in merged PR #15 |
| P2.2 | Migrations and initialization | P2.1 | Merged [PR #10](https://github.com/alaamadii/theProbrain/pull/10); snapshot/upgrade/recovery hardening merged in PR #15 |
| P2.3 | Repository and transaction slices | P2.2 | PRs [#11](https://github.com/alaamadii/theProbrain/pull/11)–[#15](https://github.com/alaamadii/theProbrain/pull/15) merged for project/task; remaining content stores implemented locally with 76 passing tests, PR pending |
| P3.1 | Project workspace application service | P2 | Implemented locally with real-SQLite tests on `feat/complete-persistence-services`; PR/CI review pending |
| P3.2–P3.3 | DevExpress desktop shell and overview | P3.1 | Backend dashboard read model and 11.01 ms representative benchmark implemented locally; presentation remains blocked on DevExpress installation/licence verification |
| P4.1–P4.2/P4.4 | Task workflows, progress query and UI | P3 | Core orchestration and recoverable milestone/task archive policy implemented locally with 119 passing tests; UI pending |
| P4.3 | Deterministic What's Next | P2 task persistence | Implemented locally with 83 passing tests; PR/CI review pending |
| P5.1–P5.4 | Knowledge, decisions, evidence | P3 | Core workflows, normalized tags/search, and recoverable child archival implemented locally with 119 passing tests; onboarding tag transfer and UI pending |
| P6.1–P6.3 | Timeline and project memory | P4/P5 | Transactional activity model, migration and filtered reads implemented locally with 109 passing tests; UI and PR/CI review pending |
| P7.1–P7.2 | Offline templates, bounded context and secret-risk redaction | Selected project/task context | Implemented locally with 90 passing tests; PR/CI review pending |
| P7.3 | Prompt editor/copy/history UI | P7.1–P7.2/P3 | UI blocked on DevExpress; retention policy pending |
| P8.1–P8.3 | Optional OpenAI provider, approval gate and protected credential | P7 | Core implemented locally with 106 passing tests; consent/settings UI, live-account verification, and PR/CI review pending |
| P9.1–P9.3 | Brief, sanitized onboarding JSON and transactional import | Persisted project content/P4 | Core implemented locally with 97 passing tests; preview/import UI and PR/CI review pending |
| P10.1 | Validated database backup/restore core | P2 | Implemented locally with 93 passing tests; recovery UI/manual Windows fault testing pending |
| P10.2–P10.4 | Threat model, fault injection and release security | P8/P9/P10.1 | Threat model, limitations, migration, troubleshooting and readiness docs implemented locally; permission/disk-full fault testing remains pending |
| P11.1–P11.4 | Full UI acceptance and release | All | Release notes and Turkish report drafts exist; UI, screenshots, packaging and F01–F11 acceptance remain blocked |

## Update rules
- Record actual PR link, commit and test evidence when each package is delivered.
- If scope changes, update the master plan, acceptance criteria and ADRs in the same PR.
- PR statuses should reflect GitHub reality, not inferred progress.
- Avoid implementation claims based solely on documentation.
