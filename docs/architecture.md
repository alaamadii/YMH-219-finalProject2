# Architecture — Foundation

## Project boundaries

```text
WinForms + DevExpress (future)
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

## Later phases (not implemented)

1. Model project context, milestones, tasks and technical decisions with invariant-focused C# domain objects.
2. Define application use cases and repository abstractions.
3. Implement SQLite persistence via EF Core migrations and safe path handling.
4. Implement project briefs, developer onboarding and prompt templates, optionally improved through an AI provider.
5. Add DevExpress WinForms UI, validation, useful empty/error states, and realistic acceptance tests.

## Security and validation

Never store API tokens in source control. Treat imported project files and repository text as untrusted input. Do not infer verified completion from written claims alone. Test behavior at each phase.

## Definition of done for foundation

Solution manifests and references exist, documentation is present, and restore/build/tests have been executed successfully in an environment with .NET 10. Remote generation alone does not prove these commands pass.
