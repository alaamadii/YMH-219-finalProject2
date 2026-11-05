# P2.3 slice 3 — task persistence and atomic dependency writes

**Status:** Merged in PR #13; audit regressions and documentation are pending audit PR CI/owner review.

## Design
- Tasks are inserted from validated `ProjectTask` aggregates and read as immutable `TaskSnapshot` DTOs; no fabricated domain rehydration.
- Task inserts use a transaction and refuse archived/missing projects. Composite FKs protect milestone ownership.
- Project-scoped listing uses bounded pagination (maximum 200) and deterministic ordering.
- Dependency insertion is **one parameterized SQLite statement** using a recursive CTE. It verifies both task IDs belong to the project, checks the project is not archived, detects a path from the proposed prerequisite back to the target task, and inserts only if it would not create a cycle.
- SQLite's single-writer serialization makes the cycle check and insert atomic **within the statement**, avoiding a read-check-write race. `UNION` deduplicates traversed nodes, avoiding unbounded recursion if historical bad data already contains cycles.
- Duplicate edge insertion returns false; invalid, cyclic, cross-project, or archived-project inserts are rejected.
- The database's composite FKs and CHECK constraints remain the last line of defense.
- No direct file path or raw untrusted SQL identifiers are accepted from callers. Interpolated parameters use EF's parameterization.

## Explicit limitations
- This is not a multi-user server database; SQLite permits one writer at a time. Busy timeout is configured in P2.2.
- `RemoveDependencyAsync` also uses a single conditional SQL statement to avoid deleting links on archived projects. It returns false if an edge is missing or the project is archived; application-level error mapping remains pending.
- Task updates, validated task rehydration, evidence links, milestone lifecycle, audit trail, and atomic multi-entity workflows remain future work.
- Dependency operations return a generic rejection for multiple invalid cases; user-friendly error mapping belongs in Application.
- A 2,000-edge persisted chain and concurrent opposing writes are covered by regression tests. This is correctness evidence, not a production benchmark; broader contention profiling remains pending.
- Tests verify cycle rejection, cross-project isolation, duplicate idempotency, persistence, archived-project restrictions, long chains, and concurrent opposing writes.
