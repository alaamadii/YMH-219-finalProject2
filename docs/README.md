# Documentation index

Documentation is a maintained part of the product, not a release-time afterthought.

## Product
- [Complete MVP delivery master plan](mvp-delivery-plan.md)
- [PR roadmap and delivery tracking](development/pr-roadmap.md)
- [Approved MVP scope and acceptance criteria](product-scope-v1.md)
- [Release acceptance matrix](acceptance-matrix.md)
- [Installation and getting started](getting-started.md)
- [User guide status](user-guide.md)

## Engineering
- [Documentation and PR standards](development/documentation-standards.md)
- [Architecture decisions](architecture/decisions/README.md)
- [Local-first architecture decision](architecture/decisions/0001-local-first-mvp.md)
- [Security and privacy baseline](security/security-baseline.md)
- [Threat model](security/threat-model.md)
- [Accessibility and keyboard requirements](accessibility.md)
- [Troubleshooting and known limitations](troubleshooting.md)
- [P0–P2 engineering audit](audits/p0-p2-engineering-audit.md)
- [P0–P2 findings register](audits/p0-p2-findings.md)

## Implemented backend foundation
- [Architecture foundation](architecture.md)
- [P2.1 SQLite model](architecture/persistence-p2.1.md)
- [P2.2 initialization and migrations](architecture/persistence-p2.2.md)
- [P2.3 repository slices](architecture/persistence-p2.3.md)
- [P2.3 project-content persistence follow-up](architecture/persistence-p2.3-project-content.md)
- [P2.3 development-phase persistence](architecture/persistence-p2.3-development-phase.md)
- [P3.1 project workspace application service](architecture/application-p3.1-project-workspace.md)
- [P3.3 offline dashboard read model](architecture/application-p3.3-dashboard.md)
- [P4 planning application workflows](architecture/application-p4-planning-workflows.md)
- [P4 deterministic What's Next planner](architecture/application-p4-whats-next.md)
- [P5 knowledge, decision, and evidence workflows](architecture/application-p5-knowledge-workflows.md)
- [Recoverable child-record archival](architecture/application-content-archive.md)
- [P6 persisted activity timeline](architecture/application-p6-timeline.md)
- [P7 offline prompt generation](architecture/application-p7-offline-prompts.md)
- [P8 optional OpenAI prompt enhancement](architecture/application-p8-openai.md)
- [Database backup and restore operations](operations/backup-restore.md)
- [Dashboard performance benchmark](performance/dashboard-benchmark.md)
- [P9 project brief and onboarding package](architecture/application-p9-onboarding.md)
- [Database migration and compatibility](database/migration-compatibility.md)
- [Onboarding JSON format v1](onboarding/format-v1.md)
- [Onboarding JSON format v2](onboarding/format-v2.md)
- [Current onboarding JSON format v3](onboarding/format-v3.md)
- [University presentation](university-presentation-tr.md) and [backend demo script](university-demo-script-tr.md)
- [Draft release notes](release/release-notes-draft.md)
- [Release-readiness checklist](release/readiness-checklist.md)
- [Turkish university report draft](university-report-tr.md)

## Planned, not yet implemented
DevExpress WinForms UI, activity timeline presentation, prompt editor/context assembly and consent UI, onboarding preview/import UI, backup/restore UI, and final Turkish university report screenshots. Add these with the corresponding implementation PRs. Never document unimplemented functionality as shipped.

## Source of truth
Product scope states **requirements**. Implementation documentation must cite actual code paths, tests and observed behavior. If requirements and implementation differ, record the gap explicitly rather than silently changing either.
