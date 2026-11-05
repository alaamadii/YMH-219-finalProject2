# PR roadmap and delivery tracking

This tracker complements the [MVP master plan](../mvp-delivery-plan.md) and [acceptance matrix](../acceptance-matrix.md). **Do not mark implementation complete until the PR is merged and acceptance evidence is recorded.**

| Work package | Scope | Dependency | Status / evidence |
| --- | --- | --- | --- |
| P0.2 | Solution and tests | none | Merged [PR #1](https://github.com/alaamadii/theProbrain/pull/1) |
| P0.4 | Approved scope and documentation | P0.2 | Merged [PR #2](https://github.com/alaamadii/theProbrain/pull/2), reconciled by [PR #3](https://github.com/alaamadii/theProbrain/pull/3) |
| P1.1 | Project aggregate and tests | P0 | Merged [PR #4](https://github.com/alaamadii/theProbrain/pull/4) |
| P0.1 | Environment/DevExpress verification | P0 | Pending |
| P0.3 | PR template, formatting and CI hardening | P0 | Draft [PR #15](https://github.com/alaamadii/theProbrain/pull/15); CI passed, owner review pending |
| P1.2 | Milestones/tasks/dependencies | P1.1 | Merged [PR #6](https://github.com/alaamadii/theProbrain/pull/6); audited with added graph regressions |
| P1.3 | Knowledge/decisions/evidence domain | P1.2 | Merged [PR #7](https://github.com/alaamadii/theProbrain/pull/7); persistence remains pending |
| P1.4 | Domain rules, progress, UML review | P1.3 | Merged [PR #8](https://github.com/alaamadii/theProbrain/pull/8); development phase remains deferred |
| P2.1 | Database schema and mappings | P1 | Merged [PR #9](https://github.com/alaamadii/theProbrain/pull/9); hardened on audit branch |
| P2.2 | Migrations and initialization | P2.1 | Merged [PR #10](https://github.com/alaamadii/theProbrain/pull/10); snapshot/upgrade/recovery hardening pending audit PR review |
| P2.3 | Repository and transaction slices | P2.2 | PRs [#11](https://github.com/alaamadii/theProbrain/pull/11)–[#14](https://github.com/alaamadii/theProbrain/pull/14) merged; project/task subset only |
| P3.1–P3.3 | Project services and desktop shell | P2 | Planned |
| P4.1–P4.4 | Tasks/progress/What's Next | P3 | Planned |
| P5.1–P5.4 | Knowledge, decisions, evidence | P3 | Planned |
| P6.1–P6.3 | Timeline and project memory | P4/P5 | Planned |
| P7.1–P7.3 | Offline prompt generation | P6 | Planned |
| P8.1–P8.3 | OpenAI integration | P7 | Planned |
| P9.1–P9.3 | Brief, onboarding, import/export | P5/P6 | Planned |
| P10.1–P10.4 | Backup, threat model, security | P2/P8/P9 | Planned |
| P11.1–P11.4 | Full UI acceptance and release | All | Planned |

## Update rules
- Record actual PR link, commit and test evidence when each package is delivered.
- If scope changes, update the master plan, acceptance criteria and ADRs in the same PR.
- PR statuses should reflect GitHub reality, not inferred progress.
- Avoid implementation claims based solely on documentation.
