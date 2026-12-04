# P5 knowledge, decision, and evidence workflows

**Status:** Core application workflows and project-scoped text search are implemented and locally verified on `feat/complete-persistence-services`; tags, destructive policy, and DevExpress screens remain pending.

`KnowledgeWorkspaceService` creates, reads, searches, and revision-safely edits knowledge entries and technical decisions. Decision status changes continue through domain rules and cannot invent implementation evidence. Evidence creation remains immutable and user-entered; adding a URL records a reference but does not check, fetch, execute, or trust its target.

Knowledge search matches bounded text against title and content. Decision search matches title, context, and rationale. Both are parameterized EF Core queries, strictly project-scoped, bounded to 200 rows, paged, and stably ordered. Stale writes produce explicit concurrency errors and never overwrite a newer revision.

Real-SQLite application tests cover search content, project isolation, revision conflicts, decision transitions, evidence creation, and invalid input bounds. Together with persistence and timeline tests, the full suite contains 111 passing tests locally on 2026-12-04.

Tags are not represented in the current schema and are not claimed. Delete/archive semantics for knowledge, decisions, and evidence also remain pending so references and audit history are not silently broken. F04/F05 are not accepted without these policies and the DevExpress user journeys.
