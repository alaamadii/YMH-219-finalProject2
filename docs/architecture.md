# Architecture — Backend foundation through P2

## Project boundaries

```text
WinForms + DevExpress (not yet implemented)
           |
           v
     Application ---> Domain
           ^
           |
    Infrastructure ---> Domain
```

The UI will call Application use cases. Infrastructure implements interfaces specified by Application and can use Domain types. At composition time the UI may reference Infrastructure to wire dependencies, but business logic must not leak into Windows Forms event handlers.

## Current project references

- Domain: no project references.
- Application -> Domain.
- Infrastructure -> Application and Domain.
- Tests -> Domain and Application.

## Implemented

1. Domain models for projects, milestones, tasks, dependencies, knowledge, decisions, evidence references, and progress.
2. Application persistence boundaries for projects, milestones, tasks, knowledge, decisions, and evidence.
3. SQLite/EF Core schema, migrations, initialization, pre-migration backup, project-content stores, and dependency transactions.
4. Revision-based optimistic concurrency for project, task, milestone, knowledge, and decision aggregates.
5. Project-scoped evidence references with same-project task ownership checks.
6. A UI-independent project workspace service for create, search, edit, lifecycle, archive, restore, and optimistic-conflict workflows.
7. Deterministic next-action planning from typed task snapshots and dependency records, with explicit blocker-resolution actions.
8. Offline prompt templates with explicit context selection, bounded deterministic rendering, source labels, and local secret-risk redaction.
9. Validated online backup and atomic database restore operations with safety backups and automatic retention.
10. Deterministic project briefs plus strict, sanitized, single-project onboarding JSON and transactional new-identity import.

## Later phases (not implemented)

1. Complete planning and knowledge use-case services, child-record search, deletion/archive policies, and cross-record transactional workflows.
2. Implement project briefs, developer onboarding and prompt templates, optionally improved through an AI provider.
3. Add DevExpress WinForms UI, validation, useful empty/error states, and realistic acceptance tests.

## Security and validation

Never store API tokens in source control. Treat imported project files and repository text as untrusted input. Do not infer verified completion from written claims alone. Test behavior at each phase.

## Verification boundary

The P0–P2 backend audit records local and CI evidence separately. Passing backend tests does not establish end-to-end desktop acceptance, backup restoration, or future AI/import/export security.
