# Project Brain Lite architecture

## Dependency boundaries

```mermaid
flowchart TB
  UI[DevExpress WinForms\nnot yet implemented] --> APP[Application\nuse cases, ports, read models]
  APP --> DOMAIN[Domain\nentities, invariants, deterministic rules]
  INFRA[Infrastructure\nSQLite, files, credentials, OpenAI] --> APP
  INFRA --> DOMAIN
  TESTS[Tests] --> DOMAIN
  TESTS --> APP
  TESTS --> INFRA
```

Domain has no EF Core, filesystem, UI, or network dependency. Application orchestrates use cases and declares ports. Infrastructure implements those ports. The future WinForms project is the composition and presentation boundary; event handlers must delegate to Application services.

## Runtime data flow

```mermaid
flowchart LR
  USER[Engineer] -->|future UI commands| USE[Application services]
  USE --> RULES[Domain rules]
  USE --> PORTS[Application ports]
  PORTS --> DB[(Per-user SQLite)]
  PORTS --> FILES[Backup / onboarding JSON]
  PORTS --> VAULT[Windows Credential Manager]
  PORTS -->|approved prompt only| OPENAI[OpenAI Responses API]
  DB --> DASH[Offline dashboard / timeline / next actions]
```

Core project management, progress, next actions, prompts, briefs, timeline, export, and recovery do not require OpenAI. AI enhancement is optional and gated by preview approval.

## Implemented backend

- Project, planning, knowledge, decision, evidence, and activity domain models.
- EF Core SQLite schema with eight forward migrations, constraints, indexes, initialization locking, integrity checking, WAL, and pre-migration backups.
- Project-scoped stores, optimistic revisions, cycle-safe dependencies, archived-project write guards, recoverable child archival, and transactional activity events.
- Project, planning, knowledge, dashboard, next-action, prompt, OpenAI, onboarding, backup, and restore application/infrastructure slices.
- Protected OpenAI credentials in Windows Credential Manager.
- Strict single-project onboarding JSON v2 with sanitization, bounds, knowledge-tag remapping, v1 import compatibility, new-identity import, and no overwrite.
- 172 automated unit and real-SQLite tests as of 2026-12-12.

## Unimplemented release boundary

The academic PDF recommends trial use, but official DevExpress WinForms EULA §1.4 prohibits creating applications/projects with that trial. Installed 26.1.7 binaries and a successful independent package restore are compatibility evidence only; no desktop composition or service wiring has been accepted in this repository.

The DevExpress WinForms executable, composition root, keyboard/navigation implementation, consent/settings screens, recovery UI, packaging, genuine screenshots, and full F01–F11 manual acceptance are not implemented. DevExpress WinForms 26.1.7 and its local package feed are installed and target-compatible, but the available Universal Trial does not authorize creating this application under its EULA. DevExpress support confirmed on 2026-12-11 that no free student licence is offered, so an authorized full licence or separate written authorization blocks UI development.
