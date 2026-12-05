# P5 knowledge, decision, and evidence workflows

**Status:** Core workflows, project-scoped text/tag search, normalized tags, and recoverable archival are implemented and locally verified; DevExpress screens remain pending.

`KnowledgeWorkspaceService` creates, reads, searches, and revision-safely edits knowledge entries and technical decisions. Decision status changes continue through domain rules and cannot invent implementation evidence. Evidence creation remains immutable and user-entered; adding a URL records a reference but does not check, fetch, execute, or trust its target.

Knowledge search matches bounded text against title and content. Decision search matches title, context, and rationale. Both are parameterized EF Core queries, strictly project-scoped, bounded to 200 rows, paged, and stably ordered. Stale writes produce explicit concurrency errors and never overwrite a newer revision.

Knowledge entries may have up to 20 normalized lowercase tags. Tags accept letters, numbers, hyphens, underscores, and periods, are limited to 40 characters, use a project/knowledge composite foreign key, and can be replaced or searched only inside the selected writable project. Tag replacement and its activity event commit together.

Real-SQLite application tests cover text/tag search, normalization, database constraints, archived and cross-project rejection, revision conflicts, decision transitions, evidence creation, and invalid input bounds. The full suite contains 131 passing tests locally on 2026-12-05.

Knowledge, decisions, and evidence are never hard-deleted. Archived records are excluded from active reads and search but retain their identities, relationships, and knowledge tags for restoration. Archive/restore events commit transactionally, and mutable revisions prevent a pre-archive editor from overwriting restored data. Onboarding schema v2 transfers normalized tags and retains safe v1 import compatibility. F04/F05 are not accepted without the DevExpress user journeys.
