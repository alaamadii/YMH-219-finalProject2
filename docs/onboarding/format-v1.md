# Onboarding package format v1

Version 1 is a legacy, import-only UTF-8 JSON document containing exactly one project and selected project-owned content. `SchemaVersion` must be `1`; unknown properties, comments, trailing commas, excessive nesting, and files over 5 MiB are rejected. New exports use [schema v2](format-v2.md).

Top-level fields:

| Field | Meaning |
| --- | --- |
| `SchemaVersion` | Exact supported format version |
| `ExportedAtUtc` | UTC export timestamp |
| `Project` | Name, description, lifecycle, and timestamps |
| `Milestones` | Project-owned milestone records |
| `Tasks` | Tasks with optional milestone IDs and truthful states |
| `Dependencies` | Task/prerequisite ID pairs |
| `Knowledge` | Knowledge title/content records |
| `Decisions` | Context, rationale, alternatives, consequences, and status |
| `Evidence` | User-entered HTTPS/HTTP references and optional task IDs |

Every section is limited to 5,000 records. IDs must be nonempty and unique, all ownership IDs must equal the exported project, dependency graphs must be valid and acyclic, and referenced milestone/task IDs must exist in the package.

Export performs conservative secret-risk redaction and reports findings for preview. Evidence URLs containing recognized credential patterns fail export. API credentials, settings, knowledge tags, activity history, database metadata, unrelated projects, and local machine paths are not v1 format fields.

Import reparses and revalidates the complete document, requires the v2-only `KnowledgeTags` field to be absent, rejects reparse-point sources, and inserts all records transactionally under a new project ID and new child IDs. It never overwrites an existing project. One local import activity event is recorded; historical activity is not invented or transferred.
