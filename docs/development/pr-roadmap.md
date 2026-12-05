# PR roadmap and delivery tracking

This tracker complements the [MVP master plan](../mvp-delivery-plan.md) and [acceptance matrix](../acceptance-matrix.md). **Do not mark implementation complete until the PR is merged and acceptance evidence is recorded.**

| Work package | Scope | Dependency | Status / evidence |
| --- | --- | --- | --- |
| P0.2 | Solution and tests | none | Merged [PR #1](https://github.com/alaamadii/theProbrain/pull/1) |
| P0.4 | Approved scope and documentation | P0.2 | Merged [PR #2](https://github.com/alaamadii/theProbrain/pull/2), reconciled by [PR #3](https://github.com/alaamadii/theProbrain/pull/3) |
| P1.1 | Project aggregate and tests | P0 | Merged [PR #4](https://github.com/alaamadii/theProbrain/pull/4) |
| P0.1 | Environment/DevExpress verification | P0 | Blocked: no installation, package, environment, registry, or licence evidence found on 2026-12-05 |
| P0.3 | PR template, formatting and CI hardening | P0 | Merged [PR #15](https://github.com/alaamadii/theProbrain/pull/15); verification check passed |
| P1.2 | Milestones/tasks/dependencies | P1.1 | Merged [PR #6](https://github.com/alaamadii/theProbrain/pull/6); audited with added graph regressions |
| P1.3 | Knowledge/decisions/evidence domain | P1.2 | Merged [PR #7](https://github.com/alaamadii/theProbrain/pull/7); persistence remains pending |
| P1.4 | Domain rules, progress, UML review | P1.3 | Merged [PR #8](https://github.com/alaamadii/theProbrain/pull/8); development phase remains deferred |
| P2.1 | Database schema and mappings | P1 | Merged [PR #9](https://github.com/alaamadii/theProbrain/pull/9); hardened in merged PR #15 |
| P2.2 | Migrations and initialization | P2.1 | Merged [PR #10](https://github.com/alaamadii/theProbrain/pull/10); snapshot/upgrade/recovery hardening merged in PR #15 |
| P2.3 | Repository and transaction slices | P2.2 | Project/task work merged through PR #15; remaining content stores merged in [PR #17](https://github.com/alaamadii/theProbrain/pull/17) |
| P3.1 | Project workspace application service | P2 | Backend merged in PR #17 with real-SQLite tests; UI pending |
| P3.2–P3.3 | DevExpress desktop shell and overview | P3.1 | Backend dashboard read model and 11.01 ms representative benchmark implemented locally; presentation remains blocked on DevExpress installation/licence verification |
| P4.1–P4.2/P4.4 | Task workflows, progress query and UI | P3 | Core orchestration and recoverable milestone/task archive policy merged in PR #18; UI pending |
| P4.3 | Deterministic What's Next | P2 task persistence | Backend merged in PR #17; UI pending |
| P5.1–P5.4 | Knowledge, decisions, evidence | P3 | Core workflows, normalized tags/search, recoverable archival, and onboarding tag transfer merged in PR #18; UI pending |
| P6.1–P6.3 | Timeline and project memory | P4/P5 | Transactional activity model, migration and filtered reads merged in PR #17; UI pending |
| P7.1–P7.2 | Offline templates, bounded context and secret-risk redaction | Selected project/task context | Backend merged in PR #17; UI pending |
| P7.3 | Prompt editor/copy/history UI | P7.1–P7.2/P3 | UI blocked on DevExpress; retention policy pending |
| P8.1–P8.3 | Optional OpenAI provider, approval gate and protected credential | P7 | Core merged in PR #17; consent/settings UI and live-account verification pending |
| P9.1–P9.3 | Brief, sanitized onboarding JSON and transactional import | Persisted project content/P4 | v1 core merged in PR #17; schema v2 tag transfer and safe v1 compatibility merged in PR #18; preview/import UI pending |
| P10.1 | Validated database backup/restore core | P2 | Core merged in PR #17; rollback and fault hardening implemented locally with 131 passing tests; recovery UI pending |
| P10.2–P10.4 | Threat model, fault injection and release security | P8/P9/P10.1 | Deterministic inaccessible-path, simulated disk-full/write-failure, interruption, cleanup, retention, and migration-failure coverage implemented locally; manual Windows ACL and clean-machine tests remain pending |
| P11.1–P11.4 | Full UI acceptance and release | All | Release notes and Turkish report drafts exist; UI, screenshots, packaging and F01–F11 acceptance remain blocked |

## Update rules
- Record actual PR link, commit and test evidence when each package is delivered.
- If scope changes, update the master plan, acceptance criteria and ADRs in the same PR.
- PR statuses should reflect GitHub reality, not inferred progress.
- Avoid implementation claims based solely on documentation.
