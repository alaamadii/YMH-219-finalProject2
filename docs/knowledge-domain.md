# P1.3 — Knowledge, decisions and evidence domain

**Status:** Domain model merged in PR #7. Validated rehydration and add/load/list/update persistence are implemented and locally verified on the project-content branch; UI, search, deletion policy, external validation and AI are not included.

## Purpose
Provide project-scoped structured memory for notes, technical decisions and user-provided evidence references. These objects will support future search, timeline, project briefs and onboarding.

## UML
```mermaid
classDiagram
  class SoftwareProject {
    +Guid Id
  }
  class KnowledgeEntry {
    +Guid Id
    +Guid ProjectId
    +string Title
    +string Content
    +Update()
  }
  class TechnicalDecision {
    +Guid Id
    +Guid ProjectId
    +DecisionStatus Status
    +string Context
    +string Rationale
    +string Alternatives
    +string Consequences
    +UpdateDetails()
    +ChangeStatus()
  }
  class EvidenceReference {
    +Guid Id
    +Guid ProjectId
    +Guid? TaskId
    +EvidenceKind Kind
    +string Label
    +Uri Url
  }
  SoftwareProject "1" --> "*" KnowledgeEntry
  SoftwareProject "1" --> "*" TechnicalDecision
  SoftwareProject "1" --> "*" EvidenceReference
  EvidenceReference "0..*" --> "0..1" ProjectTask : optional reference
```

## Invariants and rules
- All records have a nonempty project ID and generated record ID.
- Notes require nonblank title (max 160) and content (max 12000), with trim and monotonic UTC timestamps.
- Decisions require title (160), context (4000), rationale (4000); optional alternatives/consequences (4000 each).
- Decision lifecycle: Proposed → Accepted → Superseded; Proposed → Rejected. Closed decisions are read-only; a finalized decision cannot return to Proposed.
- Evidence is an immutable, user-entered reference: kind, label, absolute HTTP(S) URL and optional task ID. Embedded URL credentials are rejected. **Reference presence is not verification.**
- Invalid edits validate before mutation, preserving previous state.

## Security and limitations
- URLs are stored, not fetched or opened by the domain. HTTP URLs are allowed as references, not as approved network destinations; future UI must warn or enforce HTTPS when opening.
- No automatic validation of external links, no evidence verification service, no file attachment upload, no secret scanning of free text.
- ProjectId and optional TaskId are identifiers, not proof that referenced records exist or belong to the same project. Future application/persistence layers must enforce foreign keys and project ownership.
- No database, migrations, UI, search, CRUD services, AI, timeline or network calls are included in P1.3.

## Acceptance tests
- Create and update notes with correct project scoping and bounded fields.
- Reject invalid or backdated edits without partial mutation.
- Create and transition decisions while respecting closed states.
- Reject malformed evidence URLs, embedded credentials, empty project/task IDs and unknown enum values.
- Record CI and manual review evidence before marking implementation accepted.
