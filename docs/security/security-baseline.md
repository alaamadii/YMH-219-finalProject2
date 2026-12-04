# Security and privacy baseline

**Status:** Requirements baseline. Backend controls through the optional AI provider are partially verified; user-facing security workflows and release testing remain incomplete.

## Verified P0–P2 controls

- Project-owned task, dependency and evidence relationships use project-scoped composite foreign keys; implemented repository queries are project-scoped.
- Raw dependency SQL uses EF interpolation/parameters; SQL identifiers are static.
- Domain text/enums/URLs are bounded and validated, with additional SQLite CHECK constraints for persisted text/state.
- Local initialization uses a per-user default path, foreign keys, WAL, bounded connection/command timeouts, a cross-process initialization lock, integrity checks, pre-migration online backup and fail-closed migration behavior.
- Project/task updates use integer optimistic-concurrency revisions; stale writers do not overwrite current state.
- Local database/backup patterns and local secret configuration files are ignored by Git; the audit found no committed credentials.
- NuGet audit currently reports no known vulnerable direct or transitive packages, and advisory warnings fail the build.

These controls do not provide authorization against another Windows user who can access the database file, database encryption, a restore UI, or user-facing AI disclosure consent. Those remain release work.

The locally verified P7 follow-up adds bounded prompt input and conservative redaction of several common secret patterns. It performs no network call and stores no key. This scanner is explicitly fallible and does not replace human preview or the still-pending AI disclosure/consent workflow.

The locally verified P8 follow-up adds an explicit per-request approval gate, rejects drafts with unresolved secret-risk findings before reading credentials, sends only the approved draft to the fixed HTTPS Responses API endpoint with `store: false`, and stores the API key in the current user's Windows Credential Manager vault. Network attempts have timeout, cancellation and bounded retry behavior. Automated tests use no real key or network. UI disclosure, live-account verification, key rotation guidance, and cost presentation remain pending.

The locally verified P6 follow-up adds project-scoped immutable activity events. Fixed summaries deliberately omit user-entered project content and credentials, and polymorphic related-record IDs are resolved only inside the owning project. Events commit atomically with successful writes; the migration does not infer or backfill history.

The locally verified P10.1 follow-up adds integrity-checked online backup and atomic restore operations. Restore validates the source before mutation and preserves the current committed state in a safety backup. Backup data remains unencrypted and permission/disk-full fault injection plus recovery UI confirmation are still required.

The locally verified P9 follow-up adds a single-project export schema with no settings/credentials fields, conservative preview redaction, strict 5 MiB JSON parsing, unknown-field rejection, reparse-point rejection, relationship validation, and transactional import under new identities. The scanner remains fallible; human preview and UI confirmation are pending.

## Assets and trust boundaries
- Local project records, decisions, evidence, personal settings and onboarding exports.
- OpenAI API credentials and selected project context.
- Untrusted project descriptions, imported packages, repository content, URLs and AI output.
- Trust boundary: local app ↔ file system; local app ↔ external OpenAI API; exported project package ↔ recipient.

## Baseline controls
1. **Project isolation:** every project-owned record, query, AI context and export must be scoped to a selected project. Test attempts to cross project boundaries.
2. **Secrets:** store credentials in Windows-protected secret storage, never plaintext SQLite, source code, logs, or exported packages. Avoid including secrets in exception messages.
3. **AI privacy:** preview and explicitly approve selected context before sending. Default to minimal data. Secret scanning is fallible; user review remains required. Do not upload project files automatically.
4. **Input and imports:** validate length, type and format; enforce bounded package sizes; reject traversal paths, unsafe destinations and unexpected file formats; do not execute imported content.
5. **Database:** use EF Core parameterization, foreign keys, transactions and recoverable migrations; validate backup consistency. Do not imply SQLite encryption by default.
6. **Network:** enforce HTTPS, timeouts, cancellation, bounded retries and safe error messages. Do not automatically follow arbitrary untrusted URLs without validation.
7. **Logs:** redact sensitive data and do not log full AI prompts by default.
8. **Dependencies:** review vulnerable packages and keep CI checks updated.

## MVP exclusions and residual risks
No cloud accounts, server-side permissions, or synchronization in MVP. Local project separation is an application invariant, **not** protection from another Windows user with access to the database file. Full at-rest database encryption is not included by default; Windows filesystem permissions and optional future encryption must be assessed. An onboarding export cannot guarantee all sensitive text is detected automatically.

## Future threat-model tasks
Document attacker capabilities, misuse cases, sensitive data flows, and mitigations when SQLite, import/export, OpenAI, and any future team feature are implemented. Attach actual test evidence to the acceptance matrix.
