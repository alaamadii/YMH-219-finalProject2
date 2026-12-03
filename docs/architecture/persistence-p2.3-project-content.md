# P2.3 project-content persistence follow-up

**Status:** Implemented and locally verified on `feat/complete-persistence-services`; PR/CI review pending.

## Scope

This follow-up completes persistence access for the original P2 relational records that previously had schema only:

- `Milestone` has validated rehydration plus add, project-scoped load/list, and revision-checked update.
- `KnowledgeEntry` and `TechnicalDecision` have validated rehydration plus add, project-scoped load/list, and revision-checked update.
- `EvidenceReference` has validated rehydration plus immutable add/get/list operations. An optional task reference must resolve inside the same project.
- Application interfaces contain no EF Core types. Infrastructure implementations use bounded no-tracking reads, short-lived contexts, cancellation tokens, and explicit domain mapping.

Mutable project-content aggregates use positive integer revisions. `20261203165021_CompleteProjectContentPersistence` adds the three revision columns and CHECK constraints without changing either earlier migration. Existing valid rows upgrade with revision 1.

## Write rules

- A child write requires an existing project that is not archived.
- Loads and lists require the caller's project ID and cannot return another project's record.
- Conditional updates match project ID, record ID, and expected revision, then increment the revision atomically.
- A stale or removed record produces a type-specific concurrency exception. A missing or archived parent produces an invalid-operation error for application-layer mapping.
- Evidence remains a user-supplied reference. Persistence does not fetch its URL or upgrade it to verified proof.

## Verification

The real-SQLite suite covers identity-preserving rehydration, fresh creation, legacy migration upgrade, revision constraints, successful updates, stale writers, archived parents, cross-project evidence/task rejection, and project-scoped reads. On 2026-12-03, 76 tests passed locally with zero build warnings.

## Explicit exclusions

This slice does not implement UI, search/tags, physical deletion, activity events, cross-record application workflows, evidence URL validation over the network, or user-facing conflict resolution. Those capabilities remain pending and no F01–F11 journey is marked accepted by this backend work alone.
