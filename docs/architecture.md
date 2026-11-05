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
2. Initial Application repository/read-model boundaries for projects and task snapshots.
3. SQLite/EF Core schema, migrations, initialization, pre-migration backup, project/task stores, and dependency transactions.
4. Revision-based optimistic concurrency for project and task aggregates.

## Later phases (not implemented)

1. Complete application services and persistence ports for milestones, knowledge, decisions, and evidence.
2. Implement project briefs, developer onboarding and prompt templates, optionally improved through an AI provider.
3. Add DevExpress WinForms UI, validation, useful empty/error states, and realistic acceptance tests.

## Security and validation

Never store API tokens in source control. Treat imported project files and repository text as untrusted input. Do not infer verified completion from written claims alone. Test behavior at each phase.

## Verification boundary

The P0–P2 backend audit records local and CI evidence separately. Passing backend tests does not establish end-to-end desktop acceptance, backup restoration, or future AI/import/export security.
