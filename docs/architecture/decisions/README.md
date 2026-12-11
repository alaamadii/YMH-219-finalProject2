# Architecture Decision Records (ADRs)

ADRs preserve the context and trade-offs behind significant technical decisions.

## Index
- [ADR-0001: Local-first single-user MVP](0001-local-first-mvp.md) — Accepted
- [ADR-0002: Integer revisions and incremental migration hardening](0002-revision-concurrency-and-migration-hardening.md) — Accepted and merged in PR #15

## Template for new ADRs
```markdown
# ADR-XXXX: Decision title
Status: Proposed | Accepted | Superseded
Date: YYYY-MM-DD

## Context
What problem or constraint makes this decision necessary?

## Decision
What is chosen, including clear boundaries?

## Alternatives considered
Options and trade-offs.

## Consequences
Benefits, costs, security and operational impact.

## Verification / follow-up
What implementation or tests will demonstrate the decision?
```

Do not silently rewrite accepted historical decisions. Supersede with a new ADR when the direction materially changes.
